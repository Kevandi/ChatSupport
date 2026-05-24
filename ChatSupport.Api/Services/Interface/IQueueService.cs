using ChatSupport.Api.Models;

namespace ChatSupport.Api.Services;

public interface IQueueService
{
    /// <summary>
    /// Attempt to enqueue a new chat session.
    /// Returns (success, session, message).
    /// </summary>
    (bool Success, ChatSession? Session, string Message) TryEnqueue(string userIdentifier);

    /// <summary>
    /// Record a poll heartbeat for a session. Returns false if session not found.
    /// </summary>
    bool RecordPoll(Guid sessionId);

    /// <summary>
    /// Dequeue the next unassigned session from the primary queue (FIFO).
    /// Returns null if empty.
    /// </summary>
    ChatSession? DequeueNext();

    /// <summary>
    /// Dequeue the next unassigned session from the overflow queue (FIFO).
    /// Returns null if empty.
    /// </summary>
    ChatSession? DequeueNextOverflow();

    ChatSession? GetSession(Guid sessionId);

    IReadOnlyList<ChatSession> GetAllSessions();

    IReadOnlyList<ChatSession> GetQueuedSessions();

    QueueStatus GetQueueStatus();

    void MarkSessionInactive(Guid sessionId);

    void MarkSessionAssigned(Guid sessionId, Guid agentId);

    void CloseSession(Guid sessionId);

    /// <summary>
    /// Re-insert a session at the front of its queue after a failed assignment attempt.
    /// </summary>
    void RequeueSession(ChatSession session);
}
