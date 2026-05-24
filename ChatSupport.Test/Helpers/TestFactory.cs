using ChatSupport.Api.Configuration;
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using ChatSupport.Api.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using System;
using System.Collections.Generic;
using System.Text;

namespace ChatSupport.Test.Helpers;

/// <summary>
/// Central factory for building test doubles and pre-wired services.
/// Each Create* method returns a fresh, isolated instance.
/// </summary>
public static class TestFactory
{
    // null logger
    public static ILogger<T> NullLogger<T>()
    {
        return Microsoft.Extensions.Logging.Abstractions.NullLogger<T>.Instance;
    }

    // default settings
    public static IOptions<ChatSettings> DefaultSettings(Action<ChatSettings>? configure = null)
    {
        var s = new ChatSettings
        {
            PollIntervalSeconds = 1,
            MissedPollsBeforeInactive = 3,
            MonitorIntervalSeconds = 1,
            AssignmentIntervalSeconds = 1,
            OfficeHoursStartHour = 8,
            OfficeHoursEndHour = 20,
            QueueCapacityMultiplier = 1.5,
            BaseMaxConcurrency = 10,
            OverflowTeamSize = 6,

            Teams = new Dictionary<string, List<AgentDetails>>
            {
                ["TeamA"] = new List<AgentDetails> {
                    new AgentDetails { Level = "TeamLead", Count = 1 },
                    new AgentDetails { Level = "MidLevel", Count = 2 },
                    new AgentDetails { Level = "Junior", Count = 1 }
                },
                ["TeamB"] = new List<AgentDetails> {
                    new AgentDetails { Level = "Senior", Count = 1 },
                    new AgentDetails { Level = "MidLevel", Count = 1 },
                    new AgentDetails { Level = "Junior", Count = 2 }
                },
                ["TeamC"] = new List<AgentDetails> {
                    new AgentDetails { Level = "MidLevel", Count = 2 }
                },
                ["Overflow"] = new List<AgentDetails> {
                    new AgentDetails { Level = "Junior", Count = 6 }
                },
            }
        };
        configure?.Invoke(s);
        return Options.Create(s);
    }


    // agent builder
    public static Agent MakeAgent(
        AgentLevel level,
        TeamType team = TeamType.TeamA,
        bool isShiftActive = true,
        bool isOverflow = false,
        string? name = null)
    {
        return new Agent
        {
            Name = name ?? $"{level}-{Guid.NewGuid().ToString("N")[..4]}",
            Level = level,
            Team = team,
            IsShiftActive = isShiftActive,
            IsOverflow = isOverflow,
            CurrentShift = ShiftType.Morning
        };
    }


    // session builder
    public static ChatSession MakeSession(
        bool isOverflow = false,
        ChatSessionStatus status = ChatSessionStatus.Queued,
        string user = "test-user")
    {
        return new ChatSession
        {
            UserIdentifier = user,
            IsOverflow = isOverflow,
            Status = status,
            LastPollAt = DateTime.UtcNow
        };
    }

    // Mock IAgentService

    /// <summary>
    /// Creates a mock agent service backed by the supplied agent list.
    /// Primary capacity is computed from non-overflow active agents.
    /// Overflow capacity is computed from overflow active agents.
    /// </summary>
    public static IAgentService MockAgentService(
        List<Agent> agents,
        IOptions<ChatSettings>? settings = null)
    {
        var opts = settings ?? DefaultSettings();
        double mult = opts.Value.QueueCapacityMultiplier;

        var mock = new Mock<IAgentService>();

        mock.Setup(r => r.AllAgents)
            .Returns(() => agents.AsReadOnly());

        mock.Setup(r => r.ActiveAgents)
            .Returns(() => agents.Where(a => a.IsShiftActive).ToList().AsReadOnly());

        mock.Setup(r => r.ActiveNonOverflowAgents)
            .Returns(() => agents.Where(a => a.IsShiftActive && !a.IsOverflow).ToList().AsReadOnly());

        mock.Setup(r => r.ActiveOverflowAgents)
            .Returns(() => agents.Where(a => a.IsShiftActive && a.IsOverflow).ToList().AsReadOnly());

        mock.Setup(r => r.GetById(It.IsAny<Guid>()))
            .Returns((Guid id) => agents.FirstOrDefault(a => a.Id == id));

        mock.Setup(r => r.ComputeCapacity(It.IsAny<IEnumerable<Agent>>()))
            .Returns((IEnumerable<Agent> ag) =>
            {
                int cap = ag.Sum(a => a.ConcurrencyCapacity);
                int queue = (int)Math.Floor(cap * mult);
                return new TeamCapacity(cap, queue);
            });

        mock.Setup(r => r.PrimaryCapacity)
            .Returns(() =>
            {
                var active = agents.Where(a => a.IsShiftActive && !a.IsOverflow).ToList();
                int cap = active.Sum(a => a.ConcurrencyCapacity);
                int queue = (int)Math.Floor(cap * mult);
                return new TeamCapacity(cap, queue);
            });

        mock.Setup(r => r.OverflowCapacity)
            .Returns(() =>
            {
                var active = agents.Where(a => a.IsShiftActive && a.IsOverflow).ToList();
                int cap = active.Sum(a => a.ConcurrencyCapacity);
                int queue = (int)Math.Floor(cap * mult);
                return new TeamCapacity(cap, queue);
            });

        return mock.Object;
    }


    // mock Shift service
    public static IShiftService MockShift(bool officeHours = true, ShiftType shift = ShiftType.Morning)
    {
        var mock = new Mock<IShiftService>();

        mock.Setup(s => s.IsOfficeHours()).Returns(officeHours);
        mock.Setup(s => s.GetCurrentShift()).Returns(shift);
        mock.Setup(s => s.ApplyShiftTransitions(It.IsAny<IEnumerable<Agent>>()));

        return mock.Object;
    }


    // pre-wired QueueService
    public static QueueService CreateQueueService(
        List<Agent> agents,
        bool officeHours = true,
        Action<ChatSettings>? configureSettings = null)
    {
        var settings = DefaultSettings(configureSettings);
        var registry = MockAgentService(agents, settings);
        var shift = MockShift(officeHours);
        var logger = NullLogger<QueueService>();

        return new QueueService(registry, shift, settings, logger);
    }


    // pre-wired AgentAssignmentService
    public static AgentAssignmentService CreateAssignmentService(List<Agent> agents)
    {
        var agentService = MockAgentService(agents);
        var logger = NullLogger<AgentAssignmentService>();

        return new AgentAssignmentService(agentService, logger);
    }
}

