
using ChatSupport.Api.Configuration;
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using Microsoft.Extensions.Options;

namespace ChatSupport.Api.Services;

/// <summary>
/// Manages the primary and overflow FIFO chat queues.
/// Thread-safe via a single lock object.
/// </summary>
public class QueueService : IQueueService
{
    private readonly IAgentService _agentService;
    private readonly IShiftService _shiftService;
    private readonly ChatSettings _settings;
    private readonly ILogger<QueueService> _logger;

    // all sessions (lookup by ID)
    private readonly Dictionary<Guid, ChatSession> _sessions = new();

    // primary FIFO queue (session IDs in order)
    private readonly Queue<Guid> _primaryQueue = new();

    // overflow FIFO queue
    private readonly Queue<Guid> _overflowQueue = new();

    private readonly object _lock = new();

    public QueueService(
        IAgentService agentService,
        IShiftService shiftService,
        IOptions<ChatSettings> settings,
        ILogger<QueueService> logger)
    {
        _agentService = agentService;
        _shiftService  = shiftService;
        _settings      = settings.Value;
        _logger        = logger;
    }

    public (bool Success, ChatSession? Session, string Message) TryEnqueue(string userIdentifier)
    {
        lock (_lock)
        {
            var primaryCap = _agentService.PrimaryCapacity;
            bool isOfficeHours = _shiftService.IsOfficeHours();

            // count only Queued sessions (not Assigned/Active ones which are already handled)
            int primaryQueued = _primaryQueue.Count;
            int overflowQueued = _overflowQueue.Count;

            // check primary queue
            if (primaryQueued < primaryCap.MaxQueueLength)
            {
                var session = CreateSession(userIdentifier, isOverflow: false);
                _primaryQueue.Enqueue(session.Id);
                session.QueuePosition = primaryQueued + 1;
                _logger.LogInformation("Session {Id} queued in primary (pos {Pos}/{Max})",
                    session.Id, session.QueuePosition, primaryCap.MaxQueueLength);
                return (true, session, "OK");
            }

            // primary full — try overflow if office hours
            if (!isOfficeHours)
            {
                _logger.LogWarning("Primary queue full and outside office hours. Refusing session.");
                return (false, null, "Queue is full and overflow is not available outside office hours.");
            }

            var overflowCap = _agentService.OverflowCapacity;

            if (overflowCap.MaxQueueLength == 0)
            {
                _logger.LogWarning("Primary queue full and overflow team has no capacity. Refusing.");
                return (false, null, "Queue is full and overflow team is unavailable.");
            }

            if (overflowQueued < overflowCap.MaxQueueLength)
            {
                var session = CreateSession(userIdentifier, isOverflow: true);
                _overflowQueue.Enqueue(session.Id);
                session.QueuePosition = overflowQueued + 1;
                _logger.LogInformation("Session {Id} queued in overflow (pos {Pos}/{Max})",
                    session.Id, session.QueuePosition, overflowCap.MaxQueueLength);
                return (true, session, "OK — Overflow queue");
            }

            _logger.LogWarning("Both primary and overflow queues are full. Refusing session.");
            return (false, null, "All queues are full. Please try again later.");
        }
    }

    public bool RecordPoll(Guid sessionId)
    {
        lock (_lock)
        {
            if (!_sessions.TryGetValue(sessionId, out var session))
                return false;

            if (session.Status is ChatSessionStatus.Inactive or ChatSessionStatus.Closed or ChatSessionStatus.Refused)
                return false;

            session.LastPollAt  = DateTime.UtcNow;
            session.MissedPolls = 0;
            return true;
        }
    }

    public ChatSession? DequeueNext()
    {
        lock (_lock)
        {
            while (_primaryQueue.TryDequeue(out var id))
            {
                if (_sessions.TryGetValue(id, out var s) &&
                    s.Status == ChatSessionStatus.Queued)
                {
                    RefreshQueuePositions(_primaryQueue, _sessions);
                    return s;
                }
            }
            return null;
        }
    }

    public ChatSession? DequeueNextOverflow()
    {
        lock (_lock)
        {
            while (_overflowQueue.TryDequeue(out var id))
            {
                if (_sessions.TryGetValue(id, out var s) &&
                    s.Status == ChatSessionStatus.Queued)
                {
                    RefreshQueuePositions(_overflowQueue, _sessions);
                    return s;
                }
            }
            return null;
        }
    }

    public ChatSession? GetSession(Guid sessionId)
    {
        lock (_lock)
        {
            _sessions.TryGetValue(sessionId, out var s);
            return s;
        }
    }

    public IReadOnlyList<ChatSession> GetAllSessions()
    {
        lock (_lock) { return _sessions.Values.ToList(); }
    }

    public IReadOnlyList<ChatSession> GetQueuedSessions()
    {
        lock (_lock)
        {
            return _sessions.Values
                .Where(s => s.Status == ChatSessionStatus.Queued)
                .OrderBy(s => s.CreatedAt)
                .ToList();
        }
    }

    public QueueStatus GetQueueStatus()
    {
        lock (_lock)
        {
            var primaryCap  = _agentService.PrimaryCapacity;
            var overflowCap = _agentService.OverflowCapacity;
            bool officeHours = _shiftService.IsOfficeHours();

            return new QueueStatus
            {
                PrimaryQueueCount    = _primaryQueue.Count,
                OverflowQueueCount   = _overflowQueue.Count,
                PrimaryQueueCapacity = primaryCap.MaxQueueLength,
                OverflowQueueCapacity = overflowCap.MaxQueueLength,
                IsPrimaryFull        = _primaryQueue.Count >= primaryCap.MaxQueueLength,
                IsOverflowActive     = officeHours && overflowCap.MaxQueueLength > 0,
                IsOverflowFull       = _overflowQueue.Count >= overflowCap.MaxQueueLength,
                ActiveAgentCount     = _agentService.ActiveAgents.Count,
                TotalConcurrencyCapacity = primaryCap.ConcurrencyCapacity + overflowCap.ConcurrencyCapacity,
                IsOfficeHours        = officeHours
            };
        }
    }

    public void MarkSessionInactive(Guid sessionId)
    {
        lock (_lock)
        {
            if (_sessions.TryGetValue(sessionId, out var s))
            {
                s.Status   = ChatSessionStatus.Inactive;
                s.ClosedAt = DateTime.UtcNow;
                _logger.LogInformation("Session {Id} marked inactive.", sessionId);
            }
        }
    }

    public void MarkSessionAssigned(Guid sessionId, Guid agentId)
    {
        lock (_lock)
        {
            if (_sessions.TryGetValue(sessionId, out var s))
            {
                s.Status          = ChatSessionStatus.Assigned;
                s.AssignedAgentId = agentId;
                s.AssignedAt      = DateTime.UtcNow;
                s.QueuePosition   = null;
            }
        }
    }

    public void CloseSession(Guid sessionId)
    {
        lock (_lock)
        {
            if (_sessions.TryGetValue(sessionId, out var s))
            {
                s.Status   = ChatSessionStatus.Closed;
                s.ClosedAt = DateTime.UtcNow;
                s.QueuePosition = null;
            }
        }
    }

    public void RequeueSession(ChatSession session)
    {
        lock (_lock)
        {
            if (!_sessions.ContainsKey(session.Id)) return;

            session.Status = ChatSessionStatus.Queued;

            // re-insert at front by rebuilding the queue with this session first.
            // for primary vs overflow, check session flag.
            var targetQueue = session.IsOverflow ? _overflowQueue : _primaryQueue;

            // rebuild: prepend this session before existing entries.
            var existing = targetQueue.ToArray();
            targetQueue.Clear();
            targetQueue.Enqueue(session.Id);
            foreach (var id in existing)
                targetQueue.Enqueue(id);

            RefreshQueuePositions(targetQueue, _sessions);
        }
    }


    // helpers
    private ChatSession CreateSession(string userIdentifier, bool isOverflow)
    {
        var session = new ChatSession
        {
            UserIdentifier = userIdentifier,
            IsOverflow     = isOverflow
        };
        _sessions[session.Id] = session;
        return session;
    }

    private static void RefreshQueuePositions(Queue<Guid> queue, Dictionary<Guid, ChatSession> sessions)
    {
        int pos = 1;
        foreach (var id in queue)
        {
            if (sessions.TryGetValue(id, out var s) && s.Status == ChatSessionStatus.Queued)
                s.QueuePosition = pos++;
        }
    }
}
