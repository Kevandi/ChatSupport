
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;

namespace ChatSupport.Api.Services;

/// <summary>
/// Assigns chat sessions to agents using round-robin within seniority buckets,
/// preferring lower seniority agents first so that senior agents remain more available.
///
/// Assignment order: Junior → MidLevel → TeamLead → Senior
///
/// Within each seniority bucket, round-robin is used across agents with remaining capacity.
/// The algorithm fills each junior to their capacity before moving to mid-level, etc.
///
/// Spec example:
///   1 Senior (cap 8) + 1 Junior (cap 4), 5 chats →  4→Junior, 1→Senior  ✓
///   2 Junior + 1 Mid, 6 chats            →  3+3→Juniors, 0→Mid           ✓
/// </summary>
public class AgentAssignmentService : IAgentAssignmentService
{
    private readonly IAgentService _agentService;
    private readonly ILogger<AgentAssignmentService> _logger;

    // Round-robin pointers per level group (index into sorted agent list)
    private readonly Dictionary<AgentLevel, int> _roundRobinPointers = new()
    {
        [AgentLevel.Junior] = 0,
        [AgentLevel.MidLevel] = 0,
        [AgentLevel.Senior] = 0,
        [AgentLevel.TeamLead] = 0,
    };

    // Level assignment priority: fill juniors first, then mid, seniors, then team lead last.
    // This keeps higher-seniority agents available to assist.
    private static readonly AgentLevel[] AssignmentPriority =
    [
        AgentLevel.Junior,
        AgentLevel.MidLevel,
        AgentLevel.Senior,
        AgentLevel.TeamLead
    ];

    private readonly object _lock = new();

    public AgentAssignmentService(
        IAgentService agentService,
        ILogger<AgentAssignmentService> logger)
    {
        _agentService = agentService;
        _logger = logger;
    }

    public Agent? AssignSession(ChatSession session)
    {
        lock (_lock)
        {
            // Determine the pool of eligible agents.
            // If the session is in overflow, it should be handled by overflow agents first,
            // then regular agents if overflow is still insufficient.
            var eligibleAgents = session.IsOverflow
                ? _agentService.ActiveOverflowAgents.ToList()
                : _agentService.ActiveNonOverflowAgents.ToList();

            // If no eligible agents have space, also consider the other pool.
            if (!eligibleAgents.Any(a => a.IsAvailable))
            {
                eligibleAgents = _agentService.ActiveAgents.ToList();
            }

            foreach (var level in AssignmentPriority)
            {
                var bucket = eligibleAgents
                    .Where(a => a.Level == level && a.IsAvailable)
                    .ToList();

                if (bucket.Count == 0) continue;

                // Round-robin within this bucket
                var pointer = _roundRobinPointers[level] % bucket.Count;
                var agent = bucket[pointer];

                _roundRobinPointers[level] = (pointer + 1) % bucket.Count;

                // Assign
                agent.AssignedChatIds.Add(session.Id);

                _logger.LogInformation(
                    "Session {SessionId} assigned to agent {AgentId} ({Name}, {Level}). " +
                    "Agent load: {Load}/{Cap}",
                    session.Id, agent.Id, agent.Name, agent.Level,
                    agent.ActiveChatCount, agent.ConcurrencyCapacity);

                return agent;
            }

            _logger.LogWarning("No available agents to assign session {SessionId}.", session.Id);
            return null;
        }
    }

    public void ReleaseSession(Guid sessionId, Guid agentId)
    {
        lock (_lock)
        {
            var agent = _agentService.GetById(agentId);
            if (agent is null) return;

            agent.AssignedChatIds.Remove(sessionId);

            _logger.LogInformation(
                "Session {SessionId} released from agent {AgentId}. " +
                "Agent load: {Load}/{Cap}",
                sessionId, agentId, agent.ActiveChatCount, agent.ConcurrencyCapacity);
        }
    }
}
