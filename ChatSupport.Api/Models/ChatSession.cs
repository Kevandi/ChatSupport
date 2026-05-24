
using ChatSupport.Api.Enums;

namespace ChatSupport.Api.Models;

/// <summary>
/// Represents a customer support chat session from creation through completion.
/// Tracks the session lifecycle including queue position, agent assignment, and final status.
/// Sessions are monitored for inactivity and can be moved between primary and overflow queues.
/// </summary>
public class ChatSession
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string UserIdentifier { get; set; } = string.Empty;

    public ChatSessionStatus Status { get; set; } = ChatSessionStatus.Queued;

    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;

    public DateTime LastPollAt { get; set; } = DateTime.UtcNow;

    public DateTime? AssignedAt { get; set; }

    public DateTime? ClosedAt { get; set; }

    public Guid? AssignedAgentId { get; set; }

    /// <summary>
    /// Whether this session is in the overflow queue (vs the primary queue).
    /// </summary>
    public bool IsOverflow { get; set; }

    /// <summary>
    /// Consecutive missed polls tracked by the monitor (resets on each poll).
    /// A session is marked Inactive after 3 missed polls.
    /// </summary>
    public int MissedPolls { get; set; }

    /// <summary>Position in queue (1-based). Null when assigned or closed.</summary>
    public int? QueuePosition { get; set; }
}

