using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

/// <summary>
/// Toutes les 5 minutes : annule les séances dont l’heure de contrôle est passée et qui comptent
/// 6 participants ou moins (voir <see cref="LowAttendancePolicy"/>). L’annulation est la même que
/// celle d’un gestionnaire : crédit rendu, abonnement prolongé d’une semaine, notification et e-mail.
/// </summary>
public sealed class LowAttendanceCancellationWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<LowAttendanceCancellationWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CancelDueSessionsAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The low-attendance session scan failed.");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }

    private async Task CancelDueSessionsAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var admin = scope.ServiceProvider.GetRequiredService<IAdminService>();

        var now = DateTimeOffset.UtcNow;
        // Le contrôle le plus précoce a lieu la veille à 20h : deux jours d’avance suffisent.
        var candidates = await db.Sessions
            .Where(session => session.StartsAtUtc > now
                && session.StartsAtUtc < now.AddDays(2)
                && session.CancellationReason == null
                && session.Status != "Cancelled"
                && session.Status != "Canceled")
            .Select(session => new
            {
                session.Id,
                session.StartsAtUtc,
                Participants = session.Reservations
                    .Where(reservation => reservation.CancelledAtUtc == null)
                    .Sum(reservation => (int?)reservation.PartySize) ?? 0
            })
            .ToListAsync(ct);

        foreach (var session in candidates.Where(session =>
                     LowAttendancePolicy.CheckTimeFor(session.StartsAtUtc) <= now
                     && session.Participants <= LowAttendancePolicy.MaximumParticipantsToCancel))
        {
            var reason = $"{LowAttendancePolicy.Reason} ({session.Participants} inscrit{(session.Participants > 1 ? "s" : "")}).";
            var result = await admin.CancelSession(
                session.Id, new CancelSessionRequest { Reason = reason }, managerId: null, ct);
            logger.LogInformation(
                "Low-attendance check for session {SessionId}: {Participants} participant(s), result {Result}.",
                session.Id, session.Participants, result);
        }
    }
}
