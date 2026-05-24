
namespace ChatSupport.Api.Enums
{
    /// <summary>
    /// Represents the support team structure with primary teams and overflow capacity.
    /// Each primary team is assigned to a specific shift, with overflow providing additional coverage during office hours.
    /// </summary>
    public enum TeamType
    {
        TeamA,
        TeamB,
        TeamC,
        Overflow
    }
}
