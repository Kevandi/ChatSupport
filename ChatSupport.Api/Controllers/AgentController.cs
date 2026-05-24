using ChatSupport.Api.Models;
using ChatSupport.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ChatSupport.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class AgentController : ControllerBase
{
    private readonly IAgentService _agentService;
    private readonly IShiftService _shiftService;
    private readonly IQueueService _queueService;
    private readonly IAgentAssignmentService _assignmentService;

    public AgentController(IAgentService agentService,
                           IShiftService shiftService,
                           IQueueService queueService,
                           IAgentAssignmentService assignmentService)
    {
        _agentService = agentService;
        _shiftService = shiftService;
        _queueService = queueService;
        _assignmentService = assignmentService;
    }

    /// <summary>
    /// List all agents with their current status and load.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<AgentStatusResponse>), StatusCodes.Status200OK)]
    public IActionResult GetAll() => Ok(_agentService.AllAgents.Select(MapAgent));


    /// <summary>
    /// Get a specific agent's status.
    /// </summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AgentStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetById(Guid id)
    {
        var agent = _agentService.GetById(id);

        if (agent is null) 
                return NotFound();

        return Ok(MapAgent(agent));
    }


    /// <summary>
    /// Get the current shift.
    /// </summary>
    [HttpGet("shift/current")]
    public IActionResult GetCurrentShift() =>
        Ok(new
        {
            CurrentShift = _shiftService.GetCurrentShift().ToString(),
            IsOfficeHours = _shiftService.IsOfficeHours(),
            ServerTime = DateTime.Now.ToString("HH:mm:ss")
        });


    /// <summary>
    /// Manually trigger a shift transition evaluation.
    /// Useful for testing without waiting for the background worker.
    /// </summary>
    [HttpPost("shift/evaluate")]
    public IActionResult EvaluateShift()
    {
        _shiftService.ApplyShiftTransitions(_agentService.AllAgents);

        return Ok(new
        {
            Message = "Shift evaluation complete.",
            CurrentShift = _shiftService.GetCurrentShift().ToString(),
            ActiveAgents = _agentService.ActiveAgents.Count
        });
    }


    /// <summary>
    /// Release all sessions from an agent (e.g. emergency removal).
    /// </summary>
    [HttpPost("{id:guid}/release-all")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult ReleaseAll(Guid id)
    {
        var agent = _agentService.GetById(id);

        if (agent is null) 
            return NotFound();

        var chatIds = agent.AssignedChatIds.ToList();

        foreach (var chatId in chatIds)
        {
            _assignmentService.ReleaseSession(chatId, id);
            _queueService.CloseSession(chatId);
        }

        return Ok(new { Released = chatIds.Count });
    }

    private static AgentStatusResponse MapAgent(Agent a) =>
        new(
            AgentId: a.Id,
            Name: a.Name,
            Level: a.Level,
            Team: a.Team,
            IsShiftActive: a.IsShiftActive,
            CurrentShift: a.CurrentShift,
            ActiveChats: a.ActiveChatCount,
            ConcurrencyCapacity: a.ConcurrencyCapacity,
            AvailableSlots: a.AvailableSlots);
}
