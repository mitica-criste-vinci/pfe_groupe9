using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.ClosurePeriods;

public sealed class PublicHolidayCancellationWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<PublicHolidayCancellationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var adminService = scope.ServiceProvider.GetRequiredService<IAdminService>();
                var sessions = await db.Sessions
                    .AsNoTracking()
                    .Where(session => session.StartsAtUtc > DateTimeOffset.UtcNow
                        && session.CancellationReason == null
                        && session.Status != "Cancelled"
                        && session.Status != "Canceled")
                    .Select(session => new { session.Id, session.StartsAtUtc })
                    .ToListAsync(stoppingToken);

                var cancelledCount = 0;
                foreach (var session in sessions)
                {
                    if (!BelgianPublicHolidays.IsHoliday(session.StartsAtUtc))
                        continue;

                    var result = await adminService.CancelSession(
                        session.Id,
                        new CancelSessionRequest { Reason = "Jour férié" },
                        managerId: null,
                        ct: stoppingToken);
                    if (result == CancelSessionResult.Cancelled)
                        cancelledCount++;
                }

                if (cancelledCount > 0)
                    logger.LogInformation("Automatically cancelled {SessionCount} sessions for Belgian public holidays.",
                        cancelledCount);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Public holiday session cancellation failed.");
            }

            await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
        }
    }
}
