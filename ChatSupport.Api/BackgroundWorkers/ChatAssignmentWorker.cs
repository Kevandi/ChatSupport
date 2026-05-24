
using ChatSupport.Api.Configuration;
using ChatSupport.Api.Models;
using ChatSupport.Api.Services;
using Microsoft.Extensions.Options;

namespace SupportChat.Api.BackgroundWorkers;

/// <summary>
/// Background worker that continuously dequeues waiting sessions
/// and assigns them to available agents.
///
/// Runs every AssignmentIntervalSeconds (default: 1s).
/// Processes primary queue first, then overflow queue.
/// </summary>
public class ChatAssignmentWorker : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ChatSettings _settings;
    private readonly ILogger<ChatAssignmentWorker> _logger;

    public ChatAssignmentWorker(
        IServiceProvider services,
        IOptions<ChatSettings> settings,
        ILogger<ChatAssignmentWorker> logger)
    {
        _services = services;
        _settings = settings.Value;
        _logger   = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("ChatAssignmentWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(_settings.AssignmentIntervalSeconds), stoppingToken);

            try
            {
                await AssignPendingSessionsAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in ChatAssignmentWorker.");
            }
        }

        _logger.LogInformation("ChatAssignmentWorker stopped.");
    }

    private Task AssignPendingSessionsAsync()
    {
        var queueService  = _services.GetRequiredService<IQueueService>();
        var assignService = _services.GetRequiredService<IAgentAssignmentService>();

        // primary queue
        int primaryAssigned = 0;

        while (true)
        {
            var session = queueService.DequeueNext();

            if (session is null) 
                break;

            var agent = assignService.AssignSession(session);

            if (agent is null)
            {
                // No agents available — the session goes back to Queued conceptually,
                // but since we dequeued it we must re-enqueue. We do NOT discard it.
                // We stop processing: if one session can't be assigned, others likely can't either.
                
                _logger.LogDebug("No agent available for session {Id}; deferring.", session.Id);

                // Re-add to queue by leaving it in sessions dict with Queued status.
                // The queue service's DequeueNext skips non-Queued, so we just put it back manually.
                // Actually: DequeueNext already removed it from the internal Queue<Guid>.
                // We re-enqueue it by re-inserting in the primary queue via a special method.
                // For simplicity: mark it as still Queued and the assignment worker will pick
                // it up next time (it won't be at position in the Queue<Guid> however).
                // Best approach: we break and don't lose the session — it stays in _sessions,
                // just not in the Queue<Guid>. We need to support "re-queuing".
                RequeueSession(queueService, session);

                break;
            }

            queueService.MarkSessionAssigned(session.Id, agent.Id);
            primaryAssigned++;
        }


        // overflow queue
        int overflowAssigned = 0;

        while (true)
        {
            var session = queueService.DequeueNextOverflow();

            if (session is null) 
                break;

            var agent = assignService.AssignSession(session);

            if (agent is null)
            {
                RequeueSession(queueService, session);

                break;
            }

            queueService.MarkSessionAssigned(session.Id, agent.Id);
            overflowAssigned++;
        }

        if (primaryAssigned > 0 || overflowAssigned > 0)
        {
            _logger.LogInformation(
                "Assigned {Primary} primary + {Overflow} overflow sessions this cycle.",
                primaryAssigned, overflowAssigned);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Re-inserts a session back into the queue when no agent was available.
    /// Casts to the concrete type to access the internal re-queue method.
    /// </summary>
    private static void RequeueSession(IQueueService queueService, ChatSession session)
    {
        if (queueService is QueueService qs)
        {
            qs.RequeueSession(session);
        }
    }
}
