
using ChatSupport.Api.Configuration;
using ChatSupport.Api.Enums;
using ChatSupport.Api.Models;
using ChatSupport.Api.Services;
using Microsoft.Extensions.Options;

namespace SupportChat.Api.BackgroundWorkers;

/// <summary>
/// Background worker that monitors active sessions for missed polls.
/// A session is marked Inactive if it has not polled within
/// (PollIntervalSeconds × MissedPollsBeforeInactive) seconds.
///
/// Runs every MonitorIntervalSeconds (default: 1s).
/// </summary>
public class SessionMonitorWorker : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ChatSettings _settings;
    private readonly ILogger<SessionMonitorWorker> _logger;

    public SessionMonitorWorker(
        IServiceProvider services,
        IOptions<ChatSettings> settings,
        ILogger<SessionMonitorWorker> logger)
    {
        _services = services;
        _settings = settings.Value;
        _logger   = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SessionMonitorWorker started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromSeconds(_settings.MonitorIntervalSeconds), stoppingToken);

            try
            {
                MonitorSessions();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in SessionMonitorWorker.");
            }
        }

        _logger.LogInformation("SessionMonitorWorker stopped.");
    }

    private void MonitorSessions()
    {
        // resolve scoped services — QueueService and AgentAssignmentService are singletons
        // so we resolve directly from root provider.
        var queueService  = _services.GetRequiredService<IQueueService>();
        var assignService = _services.GetRequiredService<IAgentAssignmentService>();
        var shiftService  = _services.GetRequiredService<IShiftService>();
        var agentService = _services.GetRequiredService<IAgentService>();

        // apply shift transitions first so agents are correctly active/inactive.
        shiftService.ApplyShiftTransitions(agentService.AllAgents);

        var inactivityThreshold = TimeSpan.FromSeconds(_settings.PollIntervalSeconds * _settings.MissedPollsBeforeInactive);

        var now = DateTime.UtcNow;
        var sessions = queueService.GetAllSessions();

        foreach (var session in sessions)
        {
            // only watch sessions that are live
            if (session.Status is ChatSessionStatus.Inactive or ChatSessionStatus.Closed or ChatSessionStatus.Refused)
                continue;

            var timeSinceLastPoll = now - session.LastPollAt;

            if (timeSinceLastPoll >= inactivityThreshold)
            {
                _logger.LogWarning(
                    "Session {Id} has not polled for {Seconds:F1}s. Marking inactive.",
                    session.Id, timeSinceLastPoll.TotalSeconds);

                // release from agent if assigned
                if (session.AssignedAgentId.HasValue)
                {
                    assignService.ReleaseSession(session.Id, session.AssignedAgentId.Value);
                }

                queueService.MarkSessionInactive(session.Id);
            }
        }
    }
}
