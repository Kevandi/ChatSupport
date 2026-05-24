
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using ChatSupport.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace ChatSupport.Api.Controllers;

/// <summary>
/// Admin/monitoring endpoints for queue status and capacity.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class QueueController : ControllerBase
{
    private readonly IQueueService _queueService;
    private readonly IAgentService _agentService;

    public QueueController(IQueueService queueService, IAgentService agentService)
    {
        _queueService  = queueService;
        _agentService = agentService;
    }

    /// <summary>
    /// Get current queue status including capacity figures.
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(QueueStatus), StatusCodes.Status200OK)]
    public IActionResult GetStatus() =>
        Ok(_queueService.GetQueueStatus());


    /// <summary>
    /// Get all sessions currently waiting in the queue.
    /// </summary>
    [HttpGet("waiting")]
    [ProducesResponseType(typeof(IEnumerable<ChatSession>), StatusCodes.Status200OK)]
    public IActionResult GetWaiting() =>
        Ok(_queueService.GetQueuedSessions());


    /// <summary>
    /// Get team capacity breakdown.
    /// </summary>
    [HttpGet("capacity")]
    public IActionResult GetCapacity()
    {
        var primary  = _agentService.PrimaryCapacity;
        var overflow = _agentService.OverflowCapacity;

        var breakdown = _agentService.AllAgents
            .GroupBy(a => a.Team)
            .Select(g => new
            {
                Team = g.Key.ToString(),
                Agents = g.Select(a => new
                {
                    a.Name,
                    Seniority   = a.Level.ToString(),
                    Capacity    = a.ConcurrencyCapacity,
                    IsActive    = a.IsShiftActive,
                    ActiveChats = a.ActiveChatCount,
                    AvailSlots  = a.AvailableSlots
                }).ToList(),
                TeamCapacity        = g.Where(a => a.IsShiftActive).Sum(a => a.ConcurrencyCapacity),
                MaxQueueContribution = (int)Math.Floor(g.Where(a => a.IsShiftActive).Sum(a => a.ConcurrencyCapacity) * 1.5)
            });

        return Ok(new
        {
            PrimaryConcurrencyCapacity  = primary.ConcurrencyCapacity,
            PrimaryMaxQueueLength       = primary.MaxQueueLength,
            OverflowConcurrencyCapacity = overflow.ConcurrencyCapacity,
            OverflowMaxQueueLength      = overflow.MaxQueueLength,
            Teams                       = breakdown
        });
    }
}
