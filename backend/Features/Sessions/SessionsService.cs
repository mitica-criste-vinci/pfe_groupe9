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

        if (filters.ActivityId != null)
        {
            query = query.Where(session => session.ActivityId == filters.ActivityId);
        }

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

        var slots = await db.ActivitySchedules
            .Where(slot => db.Activities.Any(activity => activity.Id == slot.ActivityId && activity.IsActive))
            .ToListAsync(ct);
        var slotsByDay = slots.ToLookup(slot => slot.DayOfWeek);
        var closurePeriods = await db.ClosurePeriods
            .Where(period => period.StartsAtUtc < endUtc && period.EndsAtUtc > startUtc)
            .Select(period => new { period.StartsAtUtc, period.EndsAtUtc })
            .ToListAsync(ct);

        var existingKeys = (await db.Sessions
                .Where(session => session.StartsAtUtc >= startUtc &&
                                  session.StartsAtUtc < endUtc)
                .Select(session => new { session.ActivityId, session.StartsAtUtc })
                .ToListAsync(ct))
            .Select(session => (session.ActivityId, session.StartsAtUtc))
            .ToHashSet();
        var addedSessions = 0;

        for (var date = from; date < to; date = date.AddDays(1))
        {
            ct.ThrowIfCancellationRequested();
            if (BelgianPublicHolidays.IsHoliday(date))
                continue;

            foreach (var slot in slotsByDay[date.DayOfWeek])
            {
                var localStart = date.ToDateTime(slot.LocalStartTime, DateTimeKind.Unspecified);
                if (brussels.IsInvalidTime(localStart))
                    continue;

                var startsAtUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localStart, brussels));
                if (!existingKeys.Add((slot.ActivityId, startsAtUtc)))
                    continue;
                if (closurePeriods.Any(period =>
                    startsAtUtc >= period.StartsAtUtc && startsAtUtc < period.EndsAtUtc))
                    continue;

                db.Sessions.Add(new Session
                {
                    ActivityId = slot.ActivityId,
                    StartsAtUtc = startsAtUtc,
                    DurationMinutes = slot.DurationMinutes,
                    Capacity = slot.Capacity,
                    CoachName = slot.CoachName,
                    Status = "Scheduled"
                });
                addedSessions++;
            }
        }

        if (addedSessions > 0)
            await db.SaveChangesAsync(ct);
        return addedSessions;
    }

    private static DateTimeOffset ToUtcMidnight(DateOnly date, TimeZoneInfo zone)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localMidnight, zone));
    }
}
