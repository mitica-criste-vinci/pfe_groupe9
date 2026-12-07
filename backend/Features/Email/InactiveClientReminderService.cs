using Kineline.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.Email;

public sealed class InactiveClientReminderService(
    ApplicationDbContext db,
    IEmailService emailService,
    ILogger<InactiveClientReminderService> logger) : IInactiveClientReminderService
{
    private static readonly TimeSpan InactivityThreshold = TimeSpan.FromDays(60);

    public async Task SendDueRemindersAsync(CancellationToken ct)
    {
        var cutoff = DateTimeOffset.UtcNow.Subtract(InactivityThreshold);
        var lastAttendances = db.Reservations
            .Where(reservation => reservation.UserId != null
                && reservation.AttendanceStatus == "Present")
            .GroupBy(reservation => reservation.UserId!)
            .Select(group => new
            {
                UserId = group.Key,
                LastAttendanceAtUtc = group.Max(reservation => reservation.Session.StartsAtUtc)
            })
            .Where(item => item.LastAttendanceAtUtc <= cutoff);

        var candidates = await lastAttendances
            .Join(db.Users,
                attendance => attendance.UserId,
                user => user.Id,
                (attendance, user) => new { attendance.LastAttendanceAtUtc, User = user })
            .Where(item => item.User.IsActive
                && item.User.Email != null
                && db.UserRoles.Any(userRole => userRole.UserId == item.User.Id
                    && db.Roles.Any(role => role.Id == userRole.RoleId && role.Name == "Client"))
                && (item.User.LastInactivityReminderForSessionStartUtc == null
                    || item.User.LastInactivityReminderForSessionStartUtc < item.LastAttendanceAtUtc))
            .ToListAsync(ct);

        foreach (var candidate in candidates)
        {
            ct.ThrowIfCancellationRequested();
            var user = candidate.User;
            try
            {
                await emailService.SendInactivityReminderAsync(
                    user.Email!, user.FirstName, candidate.LastAttendanceAtUtc, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Unable to send inactivity reminder for user {UserId}.", user.Id);
                continue;
            }

            user.LastInactivityReminderForSessionStartUtc = candidate.LastAttendanceAtUtc;
            try
            {
                await db.SaveChangesAsync(ct);
                logger.LogInformation("Sent inactivity reminder for user {UserId}.", user.Id);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                db.Entry(user).State = EntityState.Unchanged;
                logger.LogError(exception,
                    "Email was sent but its inactivity marker could not be saved for user {UserId}.",
                    user.Id);
            }
        }
    }
}
