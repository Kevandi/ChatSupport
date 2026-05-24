
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;

namespace ChatSupport.Api.Services;

public interface IShiftService
{
    ShiftType GetCurrentShift(DateTime? currentShift = null);

    bool IsOfficeHours(DateTime? currentShift = null);

    void ApplyShiftTransitions(IEnumerable<Agent> allAgents);
}
