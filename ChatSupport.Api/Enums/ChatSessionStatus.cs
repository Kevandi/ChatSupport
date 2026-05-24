
namespace ChatSupport.Api.Enums;

/// <summary>
/// Represents the current state of a chat support session.
/// Sessions progress through states as they are queued, assigned, and resolved.
/// </summary>
public enum ChatSessionStatus
{
    Queued,
    Assigned,
    Active,
    Inactive,
    Refused,
    Closed
}