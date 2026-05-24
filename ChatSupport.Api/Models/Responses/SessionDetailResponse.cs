
using ChatSupport.Api.Enums;

namespace ChatSupport.Api.Models;

/// <summary>
/// Response payload providing comprehensive details about a chat support session.
/// Includes session lifecycle information, current status, assignment details, and activity tracking.
/// Used by administrative and monitoring endpoints to retrieve complete session state.
/// </summary>
public record SessionDetailResponse(
    Guid SessionId,
    string UserIdentifier,
    ChatSessionStatus Status,
    DateTime CreatedAt,
    DateTime LastPollAt,
    Guid? AssignedAgentId,
    int? QueuePosition,
    bool IsOverflow,
    int MissedPolls
);
