
using ChatSupport.Api.Configuration;
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using Microsoft.Extensions.Options;

namespace ChatSupport.Api.Services;

/// <summary>
/// Manages the agent registry, tracking all support agents and their availability.
/// Responsible for seeding agents from configuration, calculating team capacity,
/// and providing filtered views of agents by status and team.
/// </summary>
public class AgentService : IAgentService
{
    private readonly List<Agent> _agents;
    private readonly ChatSettings _settings;

    public AgentService(IOptions<ChatSettings> settings)
    {
        _settings = settings.Value;
        _agents = SeedAgents();
    }

    public IReadOnlyList<Agent> AllAgents => _agents;

    public IReadOnlyList<Agent> ActiveAgents =>
        _agents.Where(a => a.IsShiftActive).ToList();

    public IReadOnlyList<Agent> ActiveNonOverflowAgents =>
        _agents.Where(a => a.IsShiftActive && !a.IsOverflow).ToList();

    public IReadOnlyList<Agent> ActiveOverflowAgents =>
        _agents.Where(a => a.IsShiftActive && a.IsOverflow).ToList();

    public Agent? GetById(Guid agentId) =>
        _agents.FirstOrDefault(a => a.Id == agentId);

    public TeamCapacity ComputeCapacity(IEnumerable<Agent> agents)
    {
        int concurrency = agents.Sum(a => a.ConcurrencyCapacity);
        int maxQueue = (int)Math.Floor(concurrency * _settings.QueueCapacityMultiplier);
        return new TeamCapacity(concurrency, maxQueue);
    }

    public TeamCapacity PrimaryCapacity =>
        ComputeCapacity(ActiveNonOverflowAgents);

    public TeamCapacity OverflowCapacity =>
        ComputeCapacity(ActiveOverflowAgents);

    /// <summary>
    /// Seed the known teams based on the appsettings
    /// Team A  → Morning shift  (08:00–16:00)
    /// Team B  → Afternoon shift(16:00–00:00)
    /// Team C  → Night shift    (00:00–08:00)
    /// Overflow→ Office hours only
    /// </summary>
    private List<Agent> SeedAgents()
    {
        var agents = new List<Agent>();
        int nameIndex = 1;

        // build teams from configuration
        void AddAgentsForTeam(TeamType team, ShiftType shift)
        {
            var comp = _settings.GetTeamComposition(team.ToString());

            for (int i=0; i < comp.Count; i++)
            {
                var agentConfig = comp[i];

                for (int j = 0; j < agentConfig.Count; j++)
                {
                    var agent = CreateAgent($"Agent-{nameIndex++}", Enum.Parse<AgentLevel>(agentConfig.Level, true) , team, shift);

                    agents.Add(agent);
                }
            }
        }

        AddAgentsForTeam(TeamType.TeamA, ShiftType.Morning);
        AddAgentsForTeam(TeamType.TeamB, ShiftType.Afternoon);
        AddAgentsForTeam(TeamType.TeamC, ShiftType.Night);

        // overflow: mark as overflow and start inactive; ShiftService will activate during office hours
        var overflowComp = _settings.GetTeamComposition(TeamType.Overflow.ToString());

        for (int i = 0; i < overflowComp.Count; i++)
        {
            var agentConfig = overflowComp[i];

            for (int j = 0; j < agentConfig.Count; j++)
            {
                var agent = CreateAgent($"Overflow-{i + 1}", AgentLevel.Junior, TeamType.Overflow, ShiftType.Morning);  // always assuming agent level will be junior for overflow team
                agent.IsOverflow = true;
                agent.IsShiftActive = false; // starts inactive; ShiftService activates during office hours
                agents.Add(agent);
            }
        }

        return agents;
    }

    private static Agent CreateAgent(string name, AgentLevel agentLevel, TeamType teamType, ShiftType shift) =>
        new Agent
        {
            Name = name,
            Level = agentLevel,
            Team = teamType,
            CurrentShift = shift,
            IsShiftActive = false // ShiftService will activate based on current time
        };
}
