using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.ClosurePeriods;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public class SessionsService(ApplicationDbContext db) : ISessionsService
{
    public async Task<IReadOnlyList<SessionResponse>> GetSessions(SessionFilters filters,
        CancellationToken ct)
    {
        IQueryable<Session> query = db.Sessions;

        if (filters.ActivityId != null) query = query.Where(session => session.ActivityId == filters.ActivityId);

        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

        if (filters.StartDateInclusive is DateOnly start)
        {
            var startUtc = ToUtcMidnight(start, brussels);
            query = query.Where(session => session.StartsAtUtc >= startUtc);
        }

        if (filters.EndDateExclusive is DateOnly end)
        {
            var endUtc = ToUtcMidnight(end, brussels);
            query = query.Where(session => session.StartsAtUtc < endUtc);
        }

        return await query
            .OrderBy(session => session.StartsAtUtc)
            .ThenBy(session => session.Id)
            .Select(session => new SessionResponse(
                session.Id,
                session.Activity.Name,
                session.CoachName,
                session.StartsAtUtc,
                session.DurationMinutes,
                session.Capacity,
                session.Reservations.Where(r => r.CancelledAtUtc == null).Sum(r => r.PartySize),
                session.Status,
                session.CancellationReason
            )).ToListAsync(ct);
    }

    public async Task<SessionResponse?> GetSessionById(int sessionId)
    {
        return await db.Sessions
            .Where(session => session.Id == sessionId)
            .Select(session => new SessionResponse(
                session.Id,
                session.Activity.Name,
                session.CoachName,
                session.StartsAtUtc,
                session.DurationMinutes,
                session.Capacity,
                session.Reservations.Where(r => r.CancelledAtUtc == null).Sum(r => r.PartySize),
                session.Status,
                session.CancellationReason
            )).SingleOrDefaultAsync();
    }

    public async Task<int> GenerateSessions(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from)
            return -1;
        if (to == from)
            return 0;

        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

        var startUtc = ToUtcMidnight(from, brussels);
        var endUtc = ToUtcMidnight(to, brussels);

        // Keep the closure snapshot consistent and avoid overwriting a concurrent cancellation.
        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, ct);

        var slots = await db.ActivitySchedules
            .Where(slot => db.Activities.Any(activity => activity.Id == slot.ActivityId && activity.IsActive))
            .ToListAsync(ct);

        var slotsByDay = slots.ToLookup(slot => slot.DayOfWeek);
        // Une activité annoncée n’a pas de séance avant son lancement.
        var launches = await db.Activities
            .Where(activity => activity.StartsOn != null)
            .ToDictionaryAsync(activity => activity.Id, activity => activity.StartsOn!.Value, ct);
        var sessions = await db.Sessions
            .Where(session => session.StartsAtUtc >= startUtc && session.StartsAtUtc < endUtc)
            .ToListAsync(ct);
        var existingKeys = sessions.Select(session => (session.ActivityId, session.StartsAtUtc)).ToHashSet();

        // Include closures after midnight that overlap a session starting on the last day.
        var maxMinutes = sessions.Select(session => session.DurationMinutes)
            .Concat(slots.Select(slot => slot.DurationMinutes)).DefaultIfEmpty().Max();
        var latestEndUtc = endUtc.AddMinutes(maxMinutes);
        var closurePeriods = await db.ClosurePeriods
            .Where(closure => closure.EndsAtUtc > startUtc && closure.StartsAtUtc < latestEndUtc)
            .OrderBy(closure => closure.StartsAtUtc).ThenBy(closure => closure.Id)
            .Select(closure => new { closure.StartsAtUtc, closure.EndsAtUtc, closure.ActivityIds, closure.Reason })
            .ToListAsync(ct);
        var addedSessions = 0;

        for (var date = from; date < to; date = date.AddDays(1))
        {
            ct.ThrowIfCancellationRequested();
            if (BelgianPublicHolidays.IsHoliday(date))
                continue;

            foreach (var slot in slotsByDay[date.DayOfWeek])
            {
                if (launches.TryGetValue(slot.ActivityId, out var launch) && date < launch)
                    continue;
                var localStart = date.ToDateTime(slot.LocalStartTime, DateTimeKind.Unspecified);
                if (brussels.IsInvalidTime(localStart))
                    continue;

                var startsAtUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localStart, brussels));
                if (!existingKeys.Add((slot.ActivityId, startsAtUtc)))
                    continue;
                var endsAtUtc = startsAtUtc.AddMinutes(slot.DurationMinutes);
                if (closurePeriods.Any(closure =>
                    closure.StartsAtUtc < endsAtUtc
                    && startsAtUtc < closure.EndsAtUtc
                    && (closure.ActivityIds is null or { Length: 0 }
                        || closure.ActivityIds.Contains(slot.ActivityId))))
                    continue;

                var session = new Session
                {
                    ActivityId = slot.ActivityId,
                    StartsAtUtc = startsAtUtc,
                    DurationMinutes = slot.DurationMinutes,
                    Capacity = slot.Capacity,
                    CoachName = slot.CoachName,
                    Status = SessionStatus.Scheduled
                };
                sessions.Add(session);
                db.Sessions.Add(session);
                addedSessions++;
            }
        }

        foreach (var session in sessions)
        {
            ct.ThrowIfCancellationRequested();
            if (session.Status != SessionStatus.Closed && !(session.Status == SessionStatus.Scheduled && session.CancellationReason is null))
                continue;

            var endsAtUtc = session.StartsAtUtc.AddMinutes(session.DurationMinutes);
            var reasons = closurePeriods.Where(closure =>
                    closure.StartsAtUtc < endsAtUtc && session.StartsAtUtc < closure.EndsAtUtc &&
                    (closure.ActivityIds is null or { Length: 0 } || closure.ActivityIds.Contains(session.ActivityId)))
                .Select(closure => closure.Reason)
                .Distinct()
                .ToArray();

            session.Status = reasons.Length == 0 ? SessionStatus.Scheduled : SessionStatus.Closed;
            session.CancellationReason = reasons.Length == 0 ? null : string.Join(" · ", reasons);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return addedSessions;
    }

    private static DateTimeOffset ToUtcMidnight(DateOnly date, TimeZoneInfo zone)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localMidnight, zone));
    }
}