
namespace ChatSupport.Api.Enums
{
    /// <summary>
    /// Represents the skill/seniority level of a support agent.
    /// Each level has a different efficiency multiplier affecting concurrent chat capacity.
    /// </summary>
    public enum AgentLevel
    {
        Junior,
        MidLevel,
        Senior,
        TeamLead
    }
}
