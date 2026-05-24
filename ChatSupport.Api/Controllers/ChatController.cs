
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using ChatSupport.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ChatSupport.Api.Controllers;

/// <summary>
/// Handles user-facing chat session lifecycle:
///   POST /api/chat          → Create and queue a chat session
///   GET  /api/chat/{id}/poll → Poll session status (heartbeat)
///   POST /api/chat/{id}/close → Close a session
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ChatController : ControllerBase
{
    private readonly IQueueService _queueService;
    private readonly IAgentAssignmentService _assignmentService;
    private readonly ILogger<ChatController> _logger;

    public ChatController(
        IQueueService queueService,
        IAgentAssignmentService assignmentService,
        ILogger<ChatController> logger)
    {
        _queueService     = queueService;
        _assignmentService = assignmentService;
        _logger           = logger;
    }

    /// <summary>
    /// Create a new support chat session and place it in the queue.
    /// The client should only begin polling after receiving a 200 OK with Success = true.
    /// </summary>
    /// <param name="request">User identifier for the session.</param>
    [HttpPost]
    [ProducesResponseType(typeof(CreateChatResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CreateChatResponse), StatusCodes.Status503ServiceUnavailable)]
    public IActionResult CreateChat([FromBody] CreateChatRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UserIdentifier))
            return BadRequest(new { Error = "UserIdentifier is required." });

        var (success, session, message) = _queueService.TryEnqueue(request.UserIdentifier);

        var response = new CreateChatResponse(
            Success: success,
            SessionId: session?.Id,
            Message: message,
            QueuePosition: session?.QueuePosition);

        if (!success)
        {
            _logger.LogWarning("Chat request refused for user {User}: {Reason}",
                request.UserIdentifier, message);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, response);
        }

        _logger.LogInformation("Chat session {Id} created for user {User}.",
            session!.Id, request.UserIdentifier);
        return Ok(response);
    }

    /// <summary>
    /// Poll a session's status. Called by the client every 1 second once chat is established.
    /// Records a heartbeat to prevent the session from being marked inactive.
    /// </summary>
    /// <param name="id">Session ID.</param>
    [HttpGet("{id:guid}/poll")]
    [ProducesResponseType(typeof(PollResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public IActionResult Poll(Guid id)
    {
        var session = _queueService.GetSession(id);

        if (session is null)
            return NotFound(new { Error = $"Session {id} not found." });

        // Session is dead — tell the client to stop polling
        if (session.Status is ChatSessionStatus.Inactive or ChatSessionStatus.Closed or ChatSessionStatus.Refused)
        {
            return StatusCode(StatusCodes.Status410Gone, new PollResponse(
                SessionId: id,
                Status: session.Status,
                QueuePosition: null,
                AssignedAgentId: null,
                Message: $"Session is {session.Status}."));
        }

        // Record heartbeat
        _queueService.RecordPoll(id);

        var message = session.Status switch
        {
            ChatSessionStatus.Queued   => $"Waiting in queue (position {session.QueuePosition}).",
            ChatSessionStatus.Assigned => "You have been connected to an agent.",
            ChatSessionStatus.Active   => "Chat is active.",
            _                          => "Unknown status."
        };

        return Ok(new PollResponse(
            SessionId: id,
            Status: session.Status,
            QueuePosition: session.QueuePosition,
            AssignedAgentId: session.AssignedAgentId,
            Message: message));
    }


    /// <summary>
    /// Explicitly close a chat session (user-initiated).
    /// </summary>
    /// <param name="id">Session ID.</param>
    [HttpPost("{id:guid}/close")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult CloseSession(Guid id)
    {
        var session = _queueService.GetSession(id);
        if (session is null)
            return NotFound(new { Error = $"Session {id} not found." });

        if (session.AssignedAgentId.HasValue)
            _assignmentService.ReleaseSession(id, session.AssignedAgentId.Value);

        _queueService.CloseSession(id);

        return Ok(new { Message = "Session closed." });
    }


    /// <summary>
    /// Get details of a specific session (useful for admin/debugging).
    /// </summary>
    /// <param name="id">Session ID.</param>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(SessionDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetSession(Guid id)
    {
        var session = _queueService.GetSession(id);
        if (session is null)
            return NotFound(new { Error = $"Session {id} not found." });

        return Ok(MapToDetail(session));
    }


    /// <summary>
    /// List all sessions (admin view).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<SessionDetailResponse>), StatusCodes.Status200OK)]
    public IActionResult GetAllSessions()
    {
        var sessions = _queueService.GetAllSessions()
            .Select(MapToDetail);
        return Ok(sessions);
    }


    private static SessionDetailResponse MapToDetail(ChatSession s) =>
        new(
            SessionId: s.Id,
            UserIdentifier: s.UserIdentifier,
            Status: s.Status,
            CreatedAt: s.CreatedAt,
            LastPollAt: s.LastPollAt,
            AssignedAgentId: s.AssignedAgentId,
            QueuePosition: s.QueuePosition,
            IsOverflow: s.IsOverflow,
            MissedPolls: s.MissedPolls);
}
