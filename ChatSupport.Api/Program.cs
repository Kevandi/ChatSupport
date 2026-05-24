
using ChatSupport.Api.Configuration;
using ChatSupport.Api.Services;
using SupportChat.Api.BackgroundWorkers;

namespace ChatSupport.Api
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // configuration
            builder.Services.Configure<ChatSettings>(
                builder.Configuration.GetSection(ChatSettings.SectionName));

            // services
            builder.Services.AddSingleton<IAgentService, AgentService>();
            builder.Services.AddSingleton<IQueueService, QueueService>();
            builder.Services.AddSingleton<IAgentAssignmentService, AgentAssignmentService>();
            builder.Services.AddSingleton<IShiftService, ShiftService>();

            // background workers
            builder.Services.AddHostedService<SessionMonitorWorker>();
            builder.Services.AddHostedService<ChatAssignmentWorker>();

            // mvc / api
            builder.Services.AddControllers();

            // add Swagger services
            builder.Services.AddSwaggerGen();

            // CORS (permissive for development) ───────────────────────────────────────
            builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
                p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));
            
            var app = builder.Build();

            // configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();
            app.UseCors();
            app.UseAuthorization();
            app.MapControllers();

            // ─── Initialise shift state on startup ───────────────────────────────────────
            using (var scope = app.Services.CreateScope())
            {
                var agentRegistry = scope.ServiceProvider.GetRequiredService<IAgentService>();
                var shiftService = scope.ServiceProvider.GetRequiredService<IShiftService>();

                shiftService.ApplyShiftTransitions(agentRegistry.AllAgents);

                var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

                logger.LogInformation(
                    "Startup shift: {Shift}. Office hours: {OH}. Active agents: {Count}.",
                    shiftService.GetCurrentShift(),
                    shiftService.IsOfficeHours(),
                    agentRegistry.ActiveAgents.Count);
            }

            app.Run();
        }
    }
}
