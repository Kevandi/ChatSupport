
using ChatSupport.Api.Models;

namespace ChatSupport.Api.Services;

public interface IAgentAssignmentService
{
    /// <summary>
    /// Assign a session to the best available agent.
    /// Returns the assigned agent, or null if no agents are available.
    /// </summary>
    Agent? AssignSession(ChatSession session);

    /// <summary>
    /// Release a session from an agent (e.g. session closed/inactive).
    /// </summary>
    void ReleaseSession(Guid sessionId, Guid agentId);
}
