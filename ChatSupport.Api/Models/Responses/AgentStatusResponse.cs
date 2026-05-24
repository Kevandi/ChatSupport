
using ChatSupport.Api.Enums;

namespace ChatSupport.Api.Models;

/// <summary>
/// Response payload providing the current status and availability of a support agent.
/// Includes agent identification, team assignment, skill level, current workload, and remaining capacity.
/// Used by monitoring and management endpoints to report agent status to clients.
/// </summary>
public record AgentStatusResponse(
    Guid AgentId,
    string Name,
    AgentLevel Level,
    TeamType Team,
    bool IsShiftActive,
    ShiftType CurrentShift,
    int ActiveChats,
    int ConcurrencyCapacity,
    int AvailableSlots
);
