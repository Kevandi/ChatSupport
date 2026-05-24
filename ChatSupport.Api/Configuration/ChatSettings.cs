
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;

namespace ChatSupport.Api.Configuration;

/// <summary>
/// Agent configuration containing type and count.
/// </summary>
public class AgentDetails
{
    /// <summary>Agent level (Junior, MidLevel, Senior, TeamLead).</summary>
    public string Level { get; set; } = string.Empty;

    /// <summary>Number of agents with this type in the team.</summary>
    public int Count { get; set; }
}

public class ChatSettings
{
    public const string SectionName = "ChatSettings";

    /// <summary>Poll interval expected from clients (seconds). Used to determine missed polls.</summary>
    public int PollIntervalSeconds { get; set; } = 1;

    /// <summary>Number of consecutive missed polls before a session is marked inactive.</summary>
    public int MissedPollsBeforeInactive { get; set; } = 3;

    /// <summary>How often the monitor checks for inactive sessions (seconds).</summary>
    public int MonitorIntervalSeconds { get; set; } = 1;

    /// <summary>How often the assignment worker tries to assign queued sessions (seconds).</summary>
    public int AssignmentIntervalSeconds { get; set; } = 1;

    /// <summary>Office hours start (24h, local server time).</summary>
    public int OfficeHoursStartHour { get; set; } = 8;

    /// <summary>Office hours end (24h, local server time).</summary>
    public int OfficeHoursEndHour { get; set; } = 20;

    /// <summary>Queue capacity multiplier applied to team concurrency capacity.</summary>
    public double QueueCapacityMultiplier { get; set; } = 1.5;

    /// <summary>Base maximum concurrent chats per agent before efficiency multiplier.</summary>
    public int BaseMaxConcurrency { get; set; } = 10;

    /// <summary>Number of agents in the overflow team.</summary>
    public int OverflowTeamSize { get; set; } = 6;

    /// <summary>Team-specific configurations. Key is the team name (TeamA, TeamB, TeamC).</summary>
    public Dictionary<string, List<AgentDetails>> Teams { get; set; } = new();


    public List<AgentDetails> GetTeamComposition(string teamName)
    {
        return Teams.TryGetValue(teamName, out var config) ? config : new List<AgentDetails>();
    }
}


