using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Kineline.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.Closures;

public class ClosuresService(ApplicationDbContext db) : IClosuresService
{
    public async Task<ClosureResponse<IReadOnlyList<ClosurePeriodDto>>> GetClosurePeriods(ClosurePeriodFilters filters,
        CancellationToken ct)
    {
        if (filters.StartDateInclusive is DateOnly from && filters.EndDateExclusive is DateOnly to && from >= to)
            return ClosureResponse<IReadOnlyList<ClosurePeriodDto>>.Failure(ClosureError.InvalidDate);

        IQueryable<ClosurePeriod> query = db.ClosurePeriods;

        if (filters.ActivityId is int activityId)
            query = query.Where(closure => closure.ActivityIds == null || closure.ActivityIds.Length == 0 ||
                                           closure.ActivityIds.Contains(activityId));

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

        var periods = await query
            .OrderBy(closure => closure.StartsAtUtc)
            .ThenBy(closure => closure.Id)
            .Select(closure => new ClosurePeriodDto(
                closure.Id,
                closure.StartsAtUtc,
                closure.EndsAtUtc,
                closure.Reason,
                closure.ActivityIds
            )).ToListAsync(ct);
        return ClosureResponse<IReadOnlyList<ClosurePeriodDto>>.Success(periods);
    }

    public async Task<ClosureResponse<ClosurePeriodDto>> CreateClosurePeriod(NewClosurePeriodDto newClosure,
        CancellationToken ct)
    {
        if (newClosure.StartsAtUtc >= newClosure.EndsAtUtc)
            return ClosureResponse<ClosurePeriodDto>.Failure(ClosureError.InvalidDate);

        if (newClosure.ActivityIds is { Length: > 0 } ids)
        {
            var requestedIds = ids.Distinct().ToArray();
            var matches = await db.Activities.CountAsync(activity => requestedIds.Contains(activity.Id), ct);
            if (matches != requestedIds.Length)
                return ClosureResponse<ClosurePeriodDto>.Failure(ClosureError.InvalidActivityId);
        }

        if (DateOnly.FromDateTime(newClosure.StartsAtUtc.DateTime) <
            SessionGenerationPolicy.EndExclusive(DateOnly.FromDateTime(DateTime.UtcNow)))
            return ClosureResponse<ClosurePeriodDto>.Failure(ClosureError.CreationOverdue);
        var closure = new ClosurePeriod
        {
            StartsAtUtc = newClosure.StartsAtUtc.ToUniversalTime(),
            EndsAtUtc = newClosure.EndsAtUtc.ToUniversalTime(),
            Reason = newClosure.Reason,
            ActivityIds = newClosure.ActivityIds
        };

        db.ClosurePeriods.Add(closure);
        await db.SaveChangesAsync(ct);

        return ClosureResponse<ClosurePeriodDto>.Success(new ClosurePeriodDto(
            closure.Id,
            closure.StartsAtUtc,
            closure.EndsAtUtc,
            closure.Reason,
            closure.ActivityIds));
    }

    private static DateTimeOffset ToUtcMidnight(DateOnly date, TimeZoneInfo zone)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localMidnight, zone));
    }
}