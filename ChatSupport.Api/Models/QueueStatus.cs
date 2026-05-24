
namespace ChatSupport.Api.Models;

/// <summary>
/// Snapshot of the current queue state for status reporting.
/// </summary>
public class QueueStatus
{
    public int PrimaryQueueCount { get; set; }

    public int OverflowQueueCount { get; set; }

    public int PrimaryQueueCapacity { get; set; }

    public int OverflowQueueCapacity { get; set; }

    public bool IsPrimaryFull { get; set; }

    public bool IsOverflowActive { get; set; }

    public bool IsOverflowFull { get; set; }

    public int ActiveAgentCount { get; set; }

    public int TotalConcurrencyCapacity { get; set; }

    public bool IsOfficeHours { get; set; }
}

/// <summary>
/// Capacity figures computed from active agents.
/// </summary>
public record TeamCapacity(
    int ConcurrencyCapacity,
    int MaxQueueLength
);