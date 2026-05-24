
namespace ChatSupport.Api.Models;

/// <summary>
/// Response payload returned when a customer attempts to create a new support chat session.
/// Indicates whether the session was successfully created and provides queue information if applicable.
/// </summary>
public record CreateChatResponse(
    bool Success,
    Guid? SessionId,
    string Message,
    int? QueuePosition
);
