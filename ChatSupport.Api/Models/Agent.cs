
using ChatSupport.Api.Enums;

namespace ChatSupport.Api.Models;

/// <summary>
/// Represents a support agent with their skill level, team assignment, and current workload.
/// Agents have a concurrency capacity based on their skill level, and track assigned chat sessions.
/// Shift-based availability ensures agents only accept new assignments during their active shifts.
/// </summary>
public class Agent
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public AgentLevel Level { get; set; }

    public TeamType Team { get; set; }

    public bool IsOverflow { get; set; }

    /// <summary>
    /// IDs of chat sessions currently assigned to this agent.
    /// </summary>
    public List<Guid> AssignedChatIds { get; set; } = [];

    /// <summary>
    /// Whether this agent's shift is currently active (they are available for new assignments).
    /// When a shift ends, this becomes false and the agent finishes existing chats but gets no new ones.
    /// </summary>
    public bool IsShiftActive { get; set; } = true;

    public ShiftType CurrentShift { get; set; }

    // ─── Derived capacity calculations ───────────────────────────────────────

    /// <summary>Maximum concurrent chats before efficiency multiplier.</summary>
    public const int BaseMaxConcurrency = 10;

    public double EfficiencyMultiplier => Level switch
    {
        AgentLevel.Junior => 0.4,
        AgentLevel.MidLevel => 0.6,
        AgentLevel.Senior => 0.8,
        AgentLevel.TeamLead => 0.5,
        _ => 0.4
    };

    /// <summary>Effective chat capacity for this agent (floored).</summary>
    public int ConcurrencyCapacity => (int)Math.Floor(BaseMaxConcurrency * EfficiencyMultiplier);

    /// <summary>How many more chats this agent can accept right now.</summary>
    public int AvailableSlots => IsShiftActive
        ? Math.Max(0, ConcurrencyCapacity - AssignedChatIds.Count)
        : 0;

    public bool IsAvailable => IsShiftActive && AvailableSlots > 0;

    public int ActiveChatCount => AssignedChatIds.Count;
}
