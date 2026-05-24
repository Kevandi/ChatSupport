
using ChatSupport.Api.Enums;

namespace ChatSupport.Api.Models;

/// <summary>
/// Response payload for polling session status updates during an active chat session.
/// Returned by the client's poll endpoint to report their session status and receive current information.
/// Used to detect client inactivity and provide real-time session status to connected clients.
/// </summary>
public record PollResponse(
    Guid SessionId,
    ChatSessionStatus Status,
    int? QueuePosition,
    Guid? AssignedAgentId,
    string Message
);
