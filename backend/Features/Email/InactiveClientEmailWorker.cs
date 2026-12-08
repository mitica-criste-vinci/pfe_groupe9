namespace Kineline.Api.Features.Email;

public sealed class InactiveClientEmailWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<InactiveClientEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var reminders = scope.ServiceProvider.GetRequiredService<IInactiveClientReminderService>();
                await reminders.SendDueRemindersAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The inactive-client email scan failed.");
            }

            await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
        }
    }
}
