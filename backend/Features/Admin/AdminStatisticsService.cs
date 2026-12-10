using Kineline.Api.Data.Entities;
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

        // Courbe de fréquentation : par semaine jusqu'à ~3 mois, par mois au-delà.
        var weekly = toDate.DayNumber - fromDate.DayNumber <= 92;
        var trend = activeSessions
            .GroupBy(session => PeriodStart(LocalDate(session.StartsAtUtc), weekly))
            .Select(group =>
            {
                var groupReservations = group
                    .SelectMany(session => reservationsBySession.GetValueOrDefault(session.Id) ?? [])
                    .ToList();
                return new AttendanceTrendPoint(
                    group.Key,
                    group.Count(),
                    group.Sum(session => (long)session.Capacity),
                    groupReservations.Sum(reservation => (long)reservation.PartySize),
                    groupReservations.Where(reservation => reservation.AttendanceStatus == "Present")
                        .Sum(reservation => (long)reservation.PartySize),
                    groupReservations.Where(reservation => reservation.AttendanceStatus == "Absent")
                        .Sum(reservation => (long)reservation.PartySize));
            })
            .OrderBy(point => point.PeriodStart)
            .ToList();

        var weekdays = activeSessions
            .GroupBy(session => (int)LocalDate(session.StartsAtUtc).DayOfWeek)
            .Select(group =>
            {
                var capacity = group.Sum(session => (long)session.Capacity);
                var places = group
                    .SelectMany(session => reservationsBySession.GetValueOrDefault(session.Id) ?? [])
                    .Sum(reservation => (long)reservation.PartySize);
                return new WeekdayStatisticsResponse(
                    group.Key, group.Count(), places, capacity, capacity == 0 ? 0 : (double)places / capacity * 100);
            })
            .OrderBy(day => (day.DayOfWeek + 6) % 7)
            .ToList();

        // Clients les plus assidus sur la période (présences pointées).
        var topRows = attendanceReservations
            .Where(reservation => reservation.UserId is not null)
            .GroupBy(reservation => reservation.UserId!)
            .Select(group => new
            {
                UserId = group.Key,
                Present = group.Count(reservation => reservation.AttendanceStatus == "Present"),
                Absent = group.Count(reservation => reservation.AttendanceStatus == "Absent")
            })
            .Where(row => row.Present > 0)
            .OrderByDescending(row => row.Present).ThenBy(row => row.Absent)
            .Take(5)
            .ToList();
        var topIds = topRows.Select(row => row.UserId).ToArray();
        var topNames = await db.Users
            .Where(user => topIds.Contains(user.Id))
            .Select(user => new { user.Id, user.FirstName, user.LastName })
            .ToDictionaryAsync(user => user.Id, ct);
        var topClients = topRows
            .Where(row => topNames.ContainsKey(row.UserId))
            .Select(row => new TopClientStatisticsResponse(
                row.UserId, topNames[row.UserId].FirstName, topNames[row.UserId].LastName,
                row.Present, row.Absent, Rate(row.Present, row.Present + row.Absent)))
            .ToList();

        return new AdminStatisticsResponse(
            fromDate, toDate, summary, availableActivities,
            activityStatistics, paymentMethods, monthlyRevenue,
            weekly ? "week" : "month", trend, weekdays, topClients);
    }

    public async Task<ClientStatisticsResponse?> GetClientStatistics(string userId, CancellationToken ct)
    {
        var user = await db.Users
            .AsNoTracking()
            .Where(candidate => candidate.Id == userId)
            .Select(candidate => new
            {
                candidate.Id, candidate.FirstName, candidate.LastName,
                Email = candidate.Email ?? "", candidate.PhoneNumber
            })
            .SingleOrDefaultAsync(ct);
        if (user is null) return null;

        var now = DateTimeOffset.UtcNow;
        var reservations = await db.Reservations
            .AsNoTracking()
            .Where(reservation => reservation.UserId == userId)
            .Select(reservation => new ClientReservationRow(
                reservation.Session.StartsAtUtc,
                reservation.Session.DurationMinutes,
                reservation.Session.Activity.Name,
                reservation.Session.Status == SessionStatus.Cancelled || reservation.Session.CancellationReason != null,
                reservation.CancelledAtUtc,
                reservation.ReservedAtUtc,
                reservation.AttendanceStatus))
            .ToListAsync(ct);

        // Une séance annulée par le centre ne compte ni comme présence ni comme absence du client.
        var kept = reservations.Where(reservation => reservation.CancelledAtUtc is null && !reservation.SessionCancelled).ToList();
        var past = kept.Where(reservation => reservation.StartsAtUtc.AddMinutes(reservation.DurationMinutes) <= now).ToList();
        var present = past.Where(reservation => reservation.AttendanceStatus == "Present").ToList();
        var absentCount = past.Count(reservation => reservation.AttendanceStatus == "Absent");
        var unmarkedCount = past.Count - present.Count - absentCount;
        var clientCancelled = reservations.Count(reservation => reservation.CancelledAtUtc is not null && !reservation.SessionCancelled);
        var markedCount = present.Count + absentCount;

        var subscriptions = await db.ClientSubscriptions
            .AsNoTracking()
            .Where(subscription => subscription.UserId == userId)
            .OrderBy(subscription => subscription.PurchasedAtUtc)
            .Select(subscription => new
            {
                subscription.Id,
                PlanName = subscription.SubscriptionPlan.Name,
                ActivityName = subscription.SubscriptionPlan.SecondaryActivity != null
                    ? subscription.SubscriptionPlan.Activity.Name + " + " + subscription.SubscriptionPlan.SecondaryActivity.Name
                    : subscription.SubscriptionPlan.Activity.Name,
                subscription.PurchasedAtUtc,
                subscription.StartsAtUtc,
                subscription.ExpiresAtUtc,
                subscription.CreditsRemaining,
                CreditsTotal = subscription.SubscriptionPlan.CreditsGranted + subscription.Adjustments
                    .Where(adjustment => adjustment.Kind == AdjustmentKinds.Credits
                        && adjustment.Reason != AdjustmentReasons.ReservationCancelled)
                    .Sum(adjustment => adjustment.CreditsDelta)
            })
            .ToListAsync(ct);
        var subscriptionRows = subscriptions
            .Select(subscription => new ClientSubscriptionStatistics(
                subscription.Id, subscription.PlanName, subscription.ActivityName,
                subscription.PurchasedAtUtc, subscription.StartsAtUtc, subscription.ExpiresAtUtc,
                subscription.CreditsTotal, subscription.CreditsRemaining,
                subscription.ExpiresAtUtc <= now ? SubscriptionStates.Expired
                    : subscription.StartsAtUtc > now ? SubscriptionStates.Upcoming
                    : subscription.CreditsRemaining <= 0 ? SubscriptionStates.Exhausted
                    : SubscriptionStates.Active))
            .OrderByDescending(subscription => subscription.PurchasedAtUtc)
            .ToList();
        var purchaseGaps = subscriptions
            .Zip(subscriptions.Skip(1), (previous, next) => (next.PurchasedAtUtc - previous.PurchasedAtUtc).TotalDays)
            .ToList();
        var creditsLost = subscriptions
            .Where(subscription => subscription.ExpiresAtUtc <= now && subscription.CreditsRemaining > 0)
            .Sum(subscription => (long)subscription.CreditsRemaining);

        var totalSpent = await db.Payments
            .Where(payment => payment.UserId == userId && payment.Status == PaymentStatuses.Paid)
            .SumAsync(payment => (long)payment.AmountCents, ct);

        // 12 derniers mois, du plus ancien au mois en cours.
        var today = LocalDate(now);
        var firstMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(-11);
        var months = Enumerable.Range(0, 12)
            .Select(offset => firstMonth.AddMonths(offset))
            .Select(month =>
            {
                bool InMonth(DateTimeOffset date)
                {
                    var local = LocalDate(date);
                    return local.Year == month.Year && local.Month == month.Month;
                }
                return new ClientMonthStatistics(
                    month.Year, month.Month,
                    present.Count(reservation => InMonth(reservation.StartsAtUtc)),
                    past.Count(reservation => reservation.AttendanceStatus == "Absent" && InMonth(reservation.StartsAtUtc)),
                    reservations.Count(reservation => reservation.CancelledAtUtc is not null && !reservation.SessionCancelled
                        && InMonth(reservation.StartsAtUtc)),
                    past.Count(reservation => string.IsNullOrWhiteSpace(reservation.AttendanceStatus) && InMonth(reservation.StartsAtUtc)));
            })
            .ToList();

        var activities = past
            .GroupBy(reservation => reservation.ActivityName)
            .Select(group => new ClientActivityStatistics(
                group.Key,
                group.Count(reservation => reservation.AttendanceStatus == "Present"),
                group.Count(reservation => reservation.AttendanceStatus == "Absent")))
            .OrderByDescending(activity => activity.Present + activity.Absent)
            .ToList();

        var attendedOrBooked = kept.Select(reservation => TimeZoneInfo.ConvertTime(reservation.StartsAtUtc, BrusselsTimeZone)).ToList();
        var weekdays = attendedOrBooked
            .GroupBy(date => (int)date.DayOfWeek)
            .Select(group => new ClientWeekdayStatistics(group.Key, group.Count()))
            .OrderBy(day => (day.DayOfWeek + 6) % 7)
            .ToList();
        var favoriteDay = weekdays.OrderByDescending(day => day.Count).FirstOrDefault();
        var favoriteTime = attendedOrBooked
            .GroupBy(date => date.ToString("HH:mm"))
            .OrderByDescending(group => group.Count()).ThenBy(group => group.Key)
            .Select(group => group.Key)
            .FirstOrDefault();

        var firstSeen = reservations.Select(reservation => (DateTimeOffset?)reservation.ReservedAtUtc)
            .Concat(subscriptions.Select(subscription => (DateTimeOffset?)subscription.PurchasedAtUtc))
            .Min();
        var lastAttended = present.Select(reservation => (DateTimeOffset?)reservation.StartsAtUtc).Max();
        // Moyenne mensuelle des présences depuis la première venue (au moins un mois).
        var firstPresent = present.Select(reservation => reservation.StartsAtUtc).DefaultIfEmpty(now).Min();
        var monthsActive = Math.Max(1, (now - firstPresent).TotalDays / 30.44);

        return new ClientStatisticsResponse(
            user.Id, user.FirstName, user.LastName, user.Email, user.PhoneNumber,
            firstSeen, lastAttended,
            reservations.Count,
            clientCancelled,
            kept.Count(reservation => reservation.StartsAtUtc > now),
            present.Count, absentCount, unmarkedCount,
            Rate(present.Count, markedCount),
            Rate(absentCount, markedCount),
            Rate(clientCancelled, reservations.Count(reservation => !reservation.SessionCancelled)),
            Math.Round(present.Count / monthsActive, 1),
            favoriteDay?.DayOfWeek,
            favoriteTime,
            totalSpent,
            subscriptions.Count,
            purchaseGaps.Count == 0 ? null : Math.Round(purchaseGaps.Average()),
            creditsLost,
            months, activities, weekdays, subscriptionRows);
    }

    private static double Rate(int part, int total) => total == 0 ? 0 : Math.Round((double)part / total * 100, 1);

    private static DateOnly LocalDate(DateTimeOffset utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utc, BrusselsTimeZone).DateTime);

    /// <summary>Lundi de la semaine, ou premier jour du mois.</summary>
    private static DateOnly PeriodStart(DateOnly date, bool weekly) =>
        weekly ? date.AddDays(-(((int)date.DayOfWeek + 6) % 7)) : new DateOnly(date.Year, date.Month, 1);

    private static bool IsCancelled(SessionRow session) =>
        session.CancellationReason is not null
        || session.Status == SessionStatus.Cancelled;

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
        SessionStatus Status,
        string? CancellationReason);

    private sealed record ReservationRow(
        int SessionId,
        string? UserId,
        int PartySize,
        DateTimeOffset? CancelledAtUtc,
        string? AttendanceStatus);

    private sealed record ClientReservationRow(
        DateTimeOffset StartsAtUtc,
        int DurationMinutes,
        string ActivityName,
        bool SessionCancelled,
        DateTimeOffset? CancelledAtUtc,
        DateTimeOffset ReservedAtUtc,
        string? AttendanceStatus);

    private sealed record PaymentRow(string Method, int AmountCents, DateTimeOffset PaidAtUtc);

    private sealed record SubscriptionRow(
        string Status,
        DateTimeOffset StartsAtUtc,
        DateTimeOffset ExpiresAtUtc,
        int CreditsRemaining);
}
