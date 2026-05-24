
using ChatSupport.Api.Configuration;
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using Microsoft.Extensions.Options;

namespace ChatSupport.Api.Services;

/// <summary>
/// Determines which shift is currently active and manages shift transitions.
/// Shifts are 8-hour blocks:
///   Morning   → 08:00–16:00
///   Afternoon → 16:00–00:00
///   Night     → 00:00–08:00
/// </summary>
public class ShiftService : IShiftService
{
    private readonly ChatSettings _settings;

    public ShiftService(IOptions<ChatSettings> settings)
    {
        _settings = settings.Value;
    }

    public ShiftType GetCurrentShift(DateTime? currentShift = null)
    {
        int hour = (currentShift ?? DateTime.Now).Hour;

        return hour switch
        {
            >= 8 and < 16 => ShiftType.Morning,
            >= 16 and < 24 => ShiftType.Afternoon,
            _ => ShiftType.Night
        };
    }

    /// <summary>
    /// Office hours: 08:00–20:00 local time. Overflow is only available in office hours.
    /// </summary>
    public bool IsOfficeHours(DateTime? currentShift = null)
    {
        int hour = (currentShift ?? DateTime.Now).Hour;

        return hour >= _settings.OfficeHoursStartHour && hour < _settings.OfficeHoursEndHour;
    }

    /// <summary>
    /// Called periodically to activate/deactivate agents based on their shift.
    /// Teams are mapped to shifts:
    ///   Team A → Morning   (08:00–16:00)
    ///   Team B → Afternoon (16:00–00:00)
    ///   Team C → Night     (00:00–08:00)
    ///   Overflow → any shift during office hours
    /// </summary>
    public void ApplyShiftTransitions(IEnumerable<Agent> allAgents)
    {
        var currentShift = GetCurrentShift();
        bool officeHours = IsOfficeHours();

        foreach (var agent in allAgents)
        {
            bool shouldBeActive = agent.Team switch
            {
                TeamType.TeamA => currentShift == ShiftType.Morning,
                TeamType.TeamB => currentShift == ShiftType.Afternoon,
                TeamType.TeamC => currentShift == ShiftType.Night,
                TeamType.Overflow => officeHours,
                _ => false
            };

            // Only update if the state actually needs to change, so we don't
            // interrupt agents who are finishing their existing chats.
            if (agent.IsShiftActive && !shouldBeActive)
            {
                // Shift ending: mark inactive so no new chats are assigned.
                // The agent will finish their current assigned chats.
                agent.IsShiftActive = false;
            }
            else if (!agent.IsShiftActive && shouldBeActive)
            {
                // New shift starting: reactivate.
                agent.IsShiftActive = true;
                agent.CurrentShift = currentShift;
            }
        }
    }
}
