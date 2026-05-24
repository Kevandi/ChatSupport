
namespace ChatSupport.Api.Models;

/// <summary>
/// Request payload for initiating a new customer support chat session.
/// The provided user identifier is used to track and correlate chat sessions with customers.
/// </summary>
public record CreateChatRequest(string UserIdentifier);

