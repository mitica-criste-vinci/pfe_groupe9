using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Kineline.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.Waitlists;

public sealed class WaitlistPromotionWorker(IServiceScopeFactory scopes, ILogger<WaitlistPromotionWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await ProcessQueues(ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Unable to load reservation waitlists.");
            }
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
        }
    }

    private async Task ProcessQueues(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        // Invités non payés à temps : leurs places sont libérées avant de servir la liste d’attente.
        await PendingInvitations.Release(db, ct);
        var cutoff = DateTimeOffset.UtcNow + ReservationsService.BookingCutoff;
        var active = db.WaitlistEntries.Where(e => e.Status == WaitlistEntryStatus.Registered);
        await active.Where(e => e.Session.StartsAtUtc <= cutoff || e.Session.Status != SessionStatus.Scheduled
                || e.Session.CancellationReason != null)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.Status, WaitlistEntryStatus.Failed), ct);

        var sessions = await active.Where(e => e.Session.Capacity >
                e.Session.Reservations.Where(r => r.CancelledAtUtc == null).Sum(r => r.PartySize))
            .Select(e => e.SessionId).Distinct().ToListAsync(ct);
        foreach (var id in sessions)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    await using var booking = scopes.CreateAsyncScope();
                    if (!await booking.ServiceProvider.GetRequiredService<ReservationsService>().PromoteNext(id, ct)) break;
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Unable to promote the waitlist for session {SessionId}. Will retry.", id);
            }
        }
    }
}
