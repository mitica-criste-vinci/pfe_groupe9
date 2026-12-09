namespace Kineline.Api.Services;

public sealed class SessionGenerationWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<SessionGenerationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var sessions = scope.ServiceProvider.GetRequiredService<ISessionsService>();

                var localNow = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, brussels);
                var today = DateOnly.FromDateTime(localNow.DateTime);
                var created = await sessions.GenerateSessions(
                    today, SessionGenerationPolicy.EndExclusive(today), stoppingToken);

                logger.LogInformation("Generated {SessionCount} sessions.", created);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Session generation failed.");
            }

            await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
        }
    }
}