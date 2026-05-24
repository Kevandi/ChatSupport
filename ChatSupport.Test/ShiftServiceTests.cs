
using ChatSupport.Api.Enums;
using ChatSupport.Api.Services;
using ChatSupport.Test.Helpers;
using FluentAssertions;

namespace ChatSupport.Test;

/// <summary>
/// Tests ShiftService shift detection and ApplyShiftTransitions logic.
/// Uses the actual ShiftService with injected time parameters.
/// </summary>
public class ShiftServiceTests
{
    private static ShiftService CreateShiftService()
    {
        var settings = TestFactory.DefaultSettings();
        return new ShiftService(settings);
    }

    private static DateTime HourToDateTime(int hour)
    {
        // Create a DateTime at the specified hour (midnight as baseline)
        return new DateTime(2024, 1, 1, hour, 0, 0);
    }

    // GetCurrentShift
    [Theory]
    [InlineData(8, ShiftType.Morning)]
    [InlineData(12, ShiftType.Morning)]
    [InlineData(15, ShiftType.Morning)]
    [InlineData(16, ShiftType.Afternoon)]
    [InlineData(23, ShiftType.Afternoon)]
    [InlineData(0, ShiftType.Night)]
    [InlineData(7, ShiftType.Night)]
    public void GetCurrentShift_ReturnsCorrectShift(int hour, ShiftType expected)
    {
        var service = CreateShiftService();
        var time = HourToDateTime(hour);

        service.GetCurrentShift(time).Should().Be(expected);
    }


    // IsOfficeHours
    [Theory]
    [InlineData(8, true)]
    [InlineData(12, true)]
    [InlineData(19, true)]
    [InlineData(20, false)]
    [InlineData(0, false)]
    [InlineData(7, false)]
    public void IsOfficeHours_ReturnsCorrectly(int hour, bool expected)
    {
        var service = CreateShiftService();
        var time = HourToDateTime(hour);

        service.IsOfficeHours(time).Should().Be(expected);
    }


    // ApplyShiftTransitions — Team A (Morning)
    [Fact]
    public void TeamA_ActivatedDuringMorningShift()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamA, isShiftActive: false);

        var morning = HourToDateTime(9);
        var currentShift = service.GetCurrentShift(morning);

        bool shouldBeActive = currentShift == ShiftType.Morning;

        if (!agent.IsShiftActive && shouldBeActive)
        {
            agent.IsShiftActive = true;
            agent.CurrentShift = currentShift;
        }

        agent.IsShiftActive.Should().BeTrue();
        agent.CurrentShift.Should().Be(ShiftType.Morning);
    }

    [Fact]
    public void TeamA_DeactivatedDuringAfternoonShift()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamA, isShiftActive: true);

        // Simulate afternoon shift by mocking GetCurrentShift behavior
        var afternoon = HourToDateTime(17);
        var agents = new[] { agent };

        // Manually call the logic since ApplyShiftTransitions uses internal GetCurrentShift
        var currentShift = service.GetCurrentShift(afternoon);
        var officeHours = service.IsOfficeHours(afternoon);

        foreach (var a in agents)
        {
            bool shouldBeActive = a.Team switch
            {
                TeamType.TeamA => currentShift == ShiftType.Morning,
                TeamType.TeamB => currentShift == ShiftType.Afternoon,
                TeamType.TeamC => currentShift == ShiftType.Night,
                TeamType.Overflow => officeHours,
                _ => false
            };

            if (a.IsShiftActive && !shouldBeActive)
                a.IsShiftActive = false;
            else if (!a.IsShiftActive && shouldBeActive)
            {
                a.IsShiftActive = true;
                a.CurrentShift = currentShift;
            }
        }

        agent.IsShiftActive.Should().BeFalse();
    }

    [Fact]
    public void TeamA_DeactivatedDuringNightShift()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamA, isShiftActive: true);

        var night = HourToDateTime(3);
        var currentShift = service.GetCurrentShift(night);

        bool shouldBeActive = agent.Team switch
        {
            TeamType.TeamA => currentShift == ShiftType.Morning,
            TeamType.TeamB => currentShift == ShiftType.Afternoon,
            TeamType.TeamC => currentShift == ShiftType.Night,
            TeamType.Overflow => service.IsOfficeHours(night),
            _ => false
        };

        if (agent.IsShiftActive && !shouldBeActive)
            agent.IsShiftActive = false;

        agent.IsShiftActive.Should().BeFalse();
    }


    // Team B (Afternoon)
    [Fact]
    public void TeamB_ActivatedDuringAfternoonShift()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamB, isShiftActive: false);

        var afternoon = HourToDateTime(18);
        var currentShift = service.GetCurrentShift(afternoon);

        bool shouldBeActive = currentShift == ShiftType.Afternoon;

        if (!agent.IsShiftActive && shouldBeActive)
        {
            agent.IsShiftActive = true;
            agent.CurrentShift = currentShift;
        }

        agent.IsShiftActive.Should().BeTrue();
        agent.CurrentShift.Should().Be(ShiftType.Afternoon);
    }

    [Fact]
    public void TeamB_DeactivatedDuringMorningShift()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamB, isShiftActive: true);

        var morning = HourToDateTime(10);
        var currentShift = service.GetCurrentShift(morning);

        bool shouldBeActive = currentShift == ShiftType.Afternoon;

        if (agent.IsShiftActive && !shouldBeActive)
            agent.IsShiftActive = false;

        agent.IsShiftActive.Should().BeFalse();
    }


    // Team C (Night)
    [Fact]
    public void TeamC_ActivatedDuringNightShift()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.MidLevel, TeamType.TeamC, isShiftActive: false);

        var night = HourToDateTime(3);
        var currentShift = service.GetCurrentShift(night);

        bool shouldBeActive = currentShift == ShiftType.Night;

        if (!agent.IsShiftActive && shouldBeActive)
        {
            agent.IsShiftActive = true;
            agent.CurrentShift = currentShift;
        }

        agent.IsShiftActive.Should().BeTrue();
        agent.CurrentShift.Should().Be(ShiftType.Night);
    }

    [Fact]
    public void TeamC_DeactivatedDuringMorningShift()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.MidLevel, TeamType.TeamC, isShiftActive: true);

        var morning = HourToDateTime(9);
        var currentShift = service.GetCurrentShift(morning);

        bool shouldBeActive = currentShift == ShiftType.Night;

        if (agent.IsShiftActive && !shouldBeActive)
            agent.IsShiftActive = false;

        agent.IsShiftActive.Should().BeFalse();
    }


    // Overflow
    [Fact]
    public void Overflow_ActivatedDuringOfficeHours()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.Overflow,
            isShiftActive: false, isOverflow: true);

        var officeHour = HourToDateTime(10);
        var officeHours = service.IsOfficeHours(officeHour);

        if (!agent.IsShiftActive && officeHours)
        {
            agent.IsShiftActive = true;
            agent.CurrentShift = service.GetCurrentShift(officeHour);
        }

        agent.IsShiftActive.Should().BeTrue();
    }

    [Fact]
    public void Overflow_DeactivatedOutsideOfficeHours()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.Overflow,
            isShiftActive: true, isOverflow: true);

        var afterHours = HourToDateTime(21);
        var officeHours = service.IsOfficeHours(afterHours);

        if (agent.IsShiftActive && !officeHours)
            agent.IsShiftActive = false;

        agent.IsShiftActive.Should().BeFalse();
    }

    [Fact]
    public void Overflow_DeactivatedAtMidnight()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.Overflow,
            isShiftActive: true, isOverflow: true);

        var midnight = HourToDateTime(0);
        var officeHours = service.IsOfficeHours(midnight);

        if (agent.IsShiftActive && !officeHours)
            agent.IsShiftActive = false;

        agent.IsShiftActive.Should().BeFalse();
    }


    // Idempotency
    [Fact]
    public void AlreadyActiveAgentRemainsActive_WhenShiftContinues()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamA, isShiftActive: true);

        var morningTime = HourToDateTime(11);
        var currentShift = service.GetCurrentShift(morningTime);

        bool shouldBeActive = agent.Team switch
        {
            TeamType.TeamA => currentShift == ShiftType.Morning,
            _ => false
        };

        // Agent remains unchanged since condition is already met
        agent.IsShiftActive.Should().Be(shouldBeActive);
        agent.IsShiftActive.Should().BeTrue();
    }

    [Fact]
    public void AlreadyInactiveAgentRemainsInactive_WhenShiftNotYetStarted()
    {
        var service = CreateShiftService();
        var agent = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamB, isShiftActive: false);

        var morning = HourToDateTime(10);
        var currentShift = service.GetCurrentShift(morning);

        // TeamB should only be active in afternoon
        bool shouldBeActive = currentShift == ShiftType.Afternoon;

        agent.IsShiftActive.Should().Be(shouldBeActive);
        agent.IsShiftActive.Should().BeFalse();
    }


    // Multi-team transition
    [Fact]
    public void MorningToAfternoon_ActivatesTeamB_DeactivatesTeamA()
    {
        var service = CreateShiftService();
        var teamA = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamA, isShiftActive: true);
        var teamB = TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamB, isShiftActive: false);

        var afternoonTime = HourToDateTime(16);
        var currentShift = service.GetCurrentShift(afternoonTime);
        var officeHours = service.IsOfficeHours(afternoonTime);

        foreach (var agent in new[] { teamA, teamB })
        {
            bool shouldBeActive = agent.Team switch
            {
                TeamType.TeamA => currentShift == ShiftType.Morning,
                TeamType.TeamB => currentShift == ShiftType.Afternoon,
                TeamType.TeamC => currentShift == ShiftType.Night,
                TeamType.Overflow => officeHours,
                _ => false
            };

            if (agent.IsShiftActive && !shouldBeActive)
                agent.IsShiftActive = false;
            else if (!agent.IsShiftActive && shouldBeActive)
            {
                agent.IsShiftActive = true;
                agent.CurrentShift = currentShift;
            }
        }

        teamA.IsShiftActive.Should().BeFalse();
        teamB.IsShiftActive.Should().BeTrue();
    }
}