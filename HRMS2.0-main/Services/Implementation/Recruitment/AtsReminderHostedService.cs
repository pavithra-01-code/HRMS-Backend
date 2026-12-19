using Hrms.Services.Interface;

namespace Hrms.Services.Implementation.Recruitment;

public sealed class AtsReminderHostedService(IServiceScopeFactory scopes, ILogger<AtsReminderHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var ats = scope.ServiceProvider.GetRequiredService<IAtsService>();
                await ats.SendDueFeedbackRemindersAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "ATS L1 reminder scan skipped.");
            }
            try
            {
                await Task.Delay(TimeSpan.FromMinutes(30), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
