using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Features.SubscriptionExtensions;
using Kineline.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.Admin;

public sealed class AdminStatisticsService(ApplicationDbContext db) : IAdminStatisticsService
{
    private static readonly TimeZoneInfo BrusselsTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    public async Task<AdminStatisticsResponse> GetStatistics(
        DateOnly fromDate, DateOnly toDate, int? activityId, CancellationToken ct)
    {
        var startUtc = ToUtcMidnight(fromDate);
        var endUtc = ToUtcMidnight(toDate.AddDays(1));
        var now = DateTimeOffset.UtcNow;
        var availableActivities = await db.Activities
            .AsNoTracking()
            .Where(activity => activity.IsActive)
            .OrderBy(activity => activity.Name)
            .Select(activity => new StatisticsActivityOption(activity.Id, activity.Name))
            .ToListAsync(ct);

        var clients = db.Users.Where(user =>
            db.UserRoles.Any(userRole => userRole.UserId == user.Id
                && db.Roles.Any(role => role.Id == userRole.RoleId && role.Name == "Client")));
        var totalClients = await clients.CountAsync(ct);
        var activeClients = await clients.CountAsync(user => user.IsActive, ct);

        var sessionQuery = db.Sessions
            .AsNoTracking()
            .Where(session => session.StartsAtUtc >= startUtc && session.StartsAtUtc < endUtc);
        if (activityId is int selectedActivityId)
            sessionQuery = sessionQuery.Where(session => session.ActivityId == selectedActivityId);

        var sessions = await sessionQuery
            .Select(session => new SessionRow(
                session.Id,
                session.ActivityId,
                session.Activity.Name,
                session.StartsAtUtc,
                session.DurationMinutes,
                session.Capacity,
                session.Status,
                session.CancellationReason))
            .ToListAsync(ct);
        var cancelledSessionIds = sessions
            .Where(IsCancelled)
            .Select(session => session.Id)
            .ToHashSet();
        var sessionIds = sessions.Select(session => session.Id).ToArray();

        var reservations = await db.Reservations
            .AsNoTracking()
            .Where(reservation => sessionIds.Contains(reservation.SessionId))
            .Select(reservation => new ReservationRow(
                reservation.SessionId,
                reservation.UserId,
                reservation.PartySize,
                reservation.CancelledAtUtc,
                reservation.AttendanceStatus))
            .ToListAsync(ct);
        var activeReservations = reservations
            .Where(reservation => reservation.CancelledAtUtc is null)
            .ToList();
        var reservationsBySession = activeReservations
            .GroupBy(reservation => reservation.SessionId)
            .ToDictionary(group => group.Key, group => group.ToList());
        var reservedPlaces = activeReservations.Sum(reservation => (long)reservation.PartySize);
        var activeSessions = sessions.Where(session => !cancelledSessionIds.Contains(session.Id)).ToList();
        var totalCapacity = activeSessions.Sum(session => (long)session.Capacity);
        var occupancyRate = totalCapacity == 0 ? 0 : (double)reservedPlaces / totalCapacity * 100;
        var completedSessionIds = activeSessions
            .Where(session => session.StartsAtUtc.AddMinutes(session.DurationMinutes) <= now)
            .Select(session => session.Id)
            .ToHashSet();
        var attendanceReservations = activeReservations
            .Where(reservation => completedSessionIds.Contains(reservation.SessionId))
            .ToList();

        var cancelledReservationCount = await db.Reservations
            .CountAsync(reservation => reservation.CancelledAtUtc >= startUtc
                && reservation.CancelledAtUtc < endUtc, ct);

        var paidPayments = await db.Payments
            .AsNoTracking()
            .Where(payment => payment.Status == PaymentStatuses.Paid
                && payment.PaidAtUtc != null
                && payment.PaidAtUtc >= startUtc
                && payment.PaidAtUtc < endUtc)
            .Where(payment => activityId == null
                || (payment.Reservation != null && payment.Reservation.Session.ActivityId == activityId)
                || (payment.SubscriptionPlan != null
                    && (payment.SubscriptionPlan.ActivityId == activityId
                        || payment.SubscriptionPlan.SecondaryActivityId == activityId)))
            .Select(payment => new PaymentRow(
                payment.Method, payment.AmountCents, payment.PaidAtUtc!.Value))
            .ToListAsync(ct);

        var subscriptions = await db.ClientSubscriptions
            .AsNoTracking()
            .Where(subscription => activityId == null
                || subscription.SubscriptionPlan.ActivityId == activityId
                || subscription.SubscriptionPlan.SecondaryActivityId == activityId)
            .Select(subscription => new SubscriptionRow(
                subscription.Status,
                subscription.StartsAtUtc,
                subscription.ExpiresAtUtc,
                subscription.CreditsRemaining))
            .ToListAsync(ct);
        var activeSubscriptions = subscriptions
            .Where(subscription => subscription.Status == SubscriptionStatuses.Active
                && subscription.StartsAtUtc <= now
                && subscription.ExpiresAtUtc > now
                && subscription.CreditsRemaining > 0)
            .ToList();
        var extensionRequestStatuses = await db.SubscriptionExtensionRequests
            .AsNoTracking()
            .Where(request => request.CreatedAtUtc >= startUtc && request.CreatedAtUtc < endUtc)
            .Where(request => activityId == null
                || request.ClientSubscription.SubscriptionPlan.ActivityId == activityId
                || request.ClientSubscription.SubscriptionPlan.SecondaryActivityId == activityId)
            .Select(request => request.Status)
            .ToListAsync(ct);
        var pendingExtensionRequestCount = await db.SubscriptionExtensionRequests
            .Where(request => request.Status == ExtensionRequestStatuses.Pending)
            .Where(request => activityId == null
                || request.ClientSubscription.SubscriptionPlan.ActivityId == activityId
                || request.ClientSubscription.SubscriptionPlan.SecondaryActivityId == activityId)
            .CountAsync(ct);

        var activityStatistics = sessions
            .GroupBy(session => new { session.ActivityId, session.ActivityName })
            .Select(group =>
            {
                var groupSessions = group.ToList();
                var nonCancelledSessions = groupSessions
                    .Where(session => !cancelledSessionIds.Contains(session.Id))
                    .ToList();
                var groupReservations = nonCancelledSessions
                    .Where(session => reservationsBySession.ContainsKey(session.Id))
                    .SelectMany(session => reservationsBySession[session.Id])
                    .ToList();
                var capacity = nonCancelledSessions.Sum(session => (long)session.Capacity);
                var places = groupReservations.Sum(reservation => (long)reservation.PartySize);

                return new ActivityStatisticsResponse(
                    group.Key.ActivityId,
                    group.Key.ActivityName,
                    groupSessions.Count,
                    groupSessions.Count(session => cancelledSessionIds.Contains(session.Id)),
                    groupReservations.Count,
                    places,
                    capacity,
                    capacity == 0 ? 0 : (double)places / capacity * 100);
            })
            .OrderByDescending(activity => activity.ReservedPlaces)
            .ThenBy(activity => activity.ActivityName)
            .ToList();

        var monthlyRevenue = paidPayments
            .GroupBy(payment =>
            {
                var localDate = TimeZoneInfo.ConvertTime(payment.PaidAtUtc, BrusselsTimeZone);
                return (Year: localDate.Year, Month: localDate.Month);
            })
            .Select(group => new MonthlyRevenueStatisticsResponse(
                group.Key.Year,
                group.Key.Month,
                group.Count(),
                group.Sum(payment => (long)payment.AmountCents)))
            .OrderBy(month => month.Year)
            .ThenBy(month => month.Month)
            .ToList();

        var paymentMethods = paidPayments
            .GroupBy(payment => payment.Method)
            .Select(group => new PaymentMethodStatisticsResponse(
                group.Key,
                group.Count(),
                group.Sum(payment => (long)payment.AmountCents)))
            .OrderByDescending(method => method.AmountCents)
            .ToList();

        var summary = new AdminStatisticsSummary(
            totalClients,
            activeClients,
            activeReservations
                .Where(reservation => reservation.UserId is not null)
                .Select(reservation => reservation.UserId)
                .Distinct()
                .Count(),
            sessions.Count,
            completedSessionIds.Count,
            cancelledSessionIds.Count,
            activeReservations.Count,
            reservedPlaces,
            cancelledReservationCount,
            occupancyRate,
            attendanceReservations
                .Where(reservation => reservation.AttendanceStatus == "Present")
                .Sum(reservation => (long)reservation.PartySize),
            attendanceReservations
                .Where(reservation => reservation.AttendanceStatus == "Absent")
                .Sum(reservation => (long)reservation.PartySize),
            attendanceReservations
                .Where(reservation => string.IsNullOrWhiteSpace(reservation.AttendanceStatus))
                .Sum(reservation => (long)reservation.PartySize),
            paidPayments.Count,
            paidPayments.Sum(payment => (long)payment.AmountCents),
            activeSubscriptions.Count,
            subscriptions.Count(subscription => subscription.ExpiresAtUtc <= now),
            activeSubscriptions.Count(subscription => subscription.ExpiresAtUtc <= now.AddDays(30)),
            activeSubscriptions.Sum(subscription => (long)subscription.CreditsRemaining),
            pendingExtensionRequestCount,
            extensionRequestStatuses.Count(status => status == ExtensionRequestStatuses.Approved),
            extensionRequestStatuses.Count(status => status == ExtensionRequestStatuses.Rejected));

        return new AdminStatisticsResponse(
            fromDate, toDate, summary, availableActivities,
            activityStatistics, paymentMethods, monthlyRevenue);
    }

    private static bool IsCancelled(SessionRow session) =>
        session.CancellationReason is not null
        || session.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
        || session.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase);

    private static DateTimeOffset ToUtcMidnight(DateOnly date)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localMidnight, BrusselsTimeZone));
    }

    private sealed record SessionRow(
        int Id,
        int ActivityId,
        string ActivityName,
        DateTimeOffset StartsAtUtc,
        int DurationMinutes,
        int Capacity,
        string Status,
        string? CancellationReason);

    private sealed record ReservationRow(
        int SessionId,
        string? UserId,
        int PartySize,
        DateTimeOffset? CancelledAtUtc,
        string? AttendanceStatus);

    private sealed record PaymentRow(string Method, int AmountCents, DateTimeOffset PaidAtUtc);

    private sealed record SubscriptionRow(
        string Status,
        DateTimeOffset StartsAtUtc,
        DateTimeOffset ExpiresAtUtc,
        int CreditsRemaining);
}
