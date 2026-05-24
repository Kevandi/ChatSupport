
using ChatSupport.Api.Configuration;
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using ChatSupport.Api.Services;
using ChatSupport.Test.Helpers;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ChatSupport.Test;

/// <summary>
/// Tests AgentService capacity calculations against the spec examples.
/// All capacity = floor(sum(agentCap)), queue = floor(capacity × 1.5).
/// Using a concrete AgentService class.
/// </summary>
public class AgentServiceTests
{
    private static AgentService CreateService(Action<ChatSettings>? configure = null)
    {
        var settings = TestFactory.DefaultSettings(configure);
        return new AgentService(settings);
    }

    /// <summary>
    /// Creates a service with a custom list of agents by replacing the seeded agents.
    /// Uses reflection to inject agents directly into the service's internal list.
    /// </summary>
    private static AgentService CreateServiceWithAgents(List<Agent> customAgents, Action<ChatSettings>? configure = null)
    {
        var service = CreateService(configure);

        // Get the private _agents field and replace it with our custom list
        var agentsField = typeof(AgentService).GetField("_agents",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        agentsField?.SetValue(service, customAgents);

        return service;
    }


    // spec capacity examples
    [Fact]
    public void SpecExample_2MidAnd1Junior_Capacity16_Queue24()
    {
        // (2×6) + (1×4) = 16, queue = floor(16×1.5) = 24
        var agents = new List<Agent>
        {
            TestFactory.MakeAgent(AgentLevel.MidLevel, isShiftActive: true),
            TestFactory.MakeAgent(AgentLevel.MidLevel, isShiftActive: true),
            TestFactory.MakeAgent(AgentLevel.Junior,   isShiftActive: true),
        };

        var service = CreateServiceWithAgents(agents);
        var cap = service.PrimaryCapacity;

        cap.ConcurrencyCapacity.Should().Be(16);
        cap.MaxQueueLength.Should().Be(24);
    }

    [Fact]
    public void TeamA_Capacity_IsCorrect()
    {
        // Team A: 1×TeamLead(5) + 2×Mid(6) + 1×Junior(4) = 21, queue = floor(21×1.5) = 31
        var agents = new List<Agent>
        {
            TestFactory.MakeAgent(AgentLevel.TeamLead, TeamType.TeamA, isShiftActive: true),
            TestFactory.MakeAgent(AgentLevel.MidLevel, TeamType.TeamA, isShiftActive: true),
            TestFactory.MakeAgent(AgentLevel.MidLevel, TeamType.TeamA, isShiftActive: true),
            TestFactory.MakeAgent(AgentLevel.Junior,   TeamType.TeamA, isShiftActive: true),
        };

        var service = CreateServiceWithAgents(agents);
        var cap = service.PrimaryCapacity;

        cap.ConcurrencyCapacity.Should().Be(21);
        cap.MaxQueueLength.Should().Be(31);
    }

    [Fact]
    public void TeamB_Capacity_IsCorrect()
    {
        // Team B: 1×Senior(8) + 1×Mid(6) + 2×Junior(4) = 22, queue = floor(22×1.5) = 33
        var agents = new List<Agent>
        {
            TestFactory.MakeAgent(AgentLevel.Senior,   TeamType.TeamB, isShiftActive: true),
            TestFactory.MakeAgent(AgentLevel.MidLevel, TeamType.TeamB, isShiftActive: true),
            TestFactory.MakeAgent(AgentLevel.Junior,   TeamType.TeamB, isShiftActive: true),
            TestFactory.MakeAgent(AgentLevel.Junior,   TeamType.TeamB, isShiftActive: true),
        };

        var service = CreateServiceWithAgents(agents);
        var cap = service.PrimaryCapacity;

        cap.ConcurrencyCapacity.Should().Be(22);
        cap.MaxQueueLength.Should().Be(33);
    }

    [Fact]
    public void TeamC_Capacity_IsCorrect()
    {
        // Team C: 2×Mid(6) = 12, queue = floor(12×1.5) = 18
        var agents = new List<Agent>
        {
            TestFactory.MakeAgent(AgentLevel.MidLevel, TeamType.TeamC, isShiftActive: true),
            TestFactory.MakeAgent(AgentLevel.MidLevel, TeamType.TeamC, isShiftActive: true),
        };

        var service = CreateServiceWithAgents(agents);
        var cap = service.PrimaryCapacity;

        cap.ConcurrencyCapacity.Should().Be(12);
        cap.MaxQueueLength.Should().Be(18);
    }

    [Fact]
    public void Overflow_6Junior_Capacity24_Queue36()
    {
        // Overflow: 6×Junior(4) = 24, queue = floor(24×1.5) = 36
        var agents = Enumerable.Range(0, 6)
            .Select(_ => TestFactory.MakeAgent(AgentLevel.Junior, TeamType.Overflow,
                isShiftActive: true, isOverflow: true))
            .ToList();

        var service = CreateServiceWithAgents(agents);
        var cap = service.OverflowCapacity;

        cap.ConcurrencyCapacity.Should().Be(24);
        cap.MaxQueueLength.Should().Be(36);
    }


    // inactive agents are excluded from capacity
    [Fact]
    public void PrimaryCapacity_ExcludesInactiveAgents()
    {
        var agents = new List<Agent>
        {
            TestFactory.MakeAgent(AgentLevel.Senior,   isShiftActive: true),  // 8
            TestFactory.MakeAgent(AgentLevel.MidLevel, isShiftActive: false), // excluded
        };

        var service = CreateServiceWithAgents(agents);
        service.PrimaryCapacity.ConcurrencyCapacity.Should().Be(8);
    }

    [Fact]
    public void PrimaryCapacity_ExcludesOverflowAgents()
    {
        var agents = new List<Agent>
        {
            TestFactory.MakeAgent(AgentLevel.Junior, TeamType.TeamA,   isShiftActive: true, isOverflow: false),
            TestFactory.MakeAgent(AgentLevel.Junior, TeamType.Overflow, isShiftActive: true, isOverflow: true),
        };

        var service = CreateServiceWithAgents(agents);
        // Only the non-overflow Junior (cap 4) should count
        service.PrimaryCapacity.ConcurrencyCapacity.Should().Be(4);
    }


    // zero-agent edge cases
    [Fact]
    public void PrimaryCapacity_WithNoActiveAgents_IsZero()
    {
        var agents = new List<Agent>
        {
            TestFactory.MakeAgent(AgentLevel.Senior, isShiftActive: false),
        };

        var service = CreateServiceWithAgents(agents);
        var cap = service.PrimaryCapacity;

        cap.ConcurrencyCapacity.Should().Be(0);
        cap.MaxQueueLength.Should().Be(0);
    }


    // seeded service sanity checks
    [Fact]
    public void SeededRegistry_HasCorrectTotalAgentCount()
    {
        // 4 (TeamA) + 4 (TeamB) + 2 (TeamC) + 6 (Overflow) = 16
        var service = CreateService();
        service.AllAgents.Should().HaveCount(16);
    }

    [Fact]
    public void SeededRegistry_OverflowAgentsAreAllJunior()
    {
        var service = CreateService();
        var overflow = service.AllAgents.Where(a => a.IsOverflow).ToList();

        overflow.Should().HaveCount(6);
        overflow.Should().OnlyContain(a => a.Level == AgentLevel.Junior);
    }

    [Fact]
    public void SeededRegistry_AllAgentsStartInactive()
    {
        // Agents are seeded inactive; ShiftService activates them at startup.
        var service = CreateService();
        service.AllAgents.Should().OnlyContain(a => !a.IsShiftActive);
    }
}