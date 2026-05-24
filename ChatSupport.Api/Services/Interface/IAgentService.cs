
using ChatSupport.Api.Models;

namespace ChatSupport.Api.Services;

public interface IAgentService
{
    IReadOnlyList<Agent> AllAgents { get; }

    IReadOnlyList<Agent> ActiveAgents { get; }

    IReadOnlyList<Agent> ActiveNonOverflowAgents { get; }

    IReadOnlyList<Agent> ActiveOverflowAgents { get; }

    Agent? GetById(Guid agentId);

    /// <summary>Compute team capacity from the given agent list.</summary>
    TeamCapacity ComputeCapacity(IEnumerable<Agent> agents);

    /// <summary>Primary team capacity (non-overflow active agents).</summary>
    TeamCapacity PrimaryCapacity { get; }

    /// <summary>Overflow team capacity.</summary>
    TeamCapacity OverflowCapacity { get; }

}
