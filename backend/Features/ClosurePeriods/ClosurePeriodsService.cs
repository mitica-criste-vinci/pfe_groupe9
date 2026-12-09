using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.Admin;
using Kineline.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.ClosurePeriods;

public sealed class ClosurePeriodsService(
    ApplicationDbContext db,
    IAdminService adminService) : IClosurePeriodsService
{
    public async Task<ClosureResponse<IReadOnlyList<ClosurePeriodDto>>> GetClosurePeriods(
        ClosurePeriodFilters filters, CancellationToken ct)
    {
        if (filters.StartDateInclusive is DateOnly from &&
            filters.EndDateExclusive is DateOnly to &&
            from >= to)
            return ClosureResponse<IReadOnlyList<ClosurePeriodDto>>.Failure(ClosureError.InvalidDate);

        IQueryable<ClosurePeriod> query = db.ClosurePeriods;

        if (filters.ActivityId is int activityId)
            query = query.Where(closure => closure.ActivityIds == null || closure.ActivityIds.Length == 0 ||
                                           closure.ActivityIds.Contains(activityId));

        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

        if (filters.StartDateInclusive is DateOnly start)
        {
            var startUtc = ToUtcMidnight(start, brussels);
            query = query.Where(closure => closure.StartsAtUtc >= startUtc);
        }

        if (filters.EndDateExclusive is DateOnly end)
        {
            var endUtc = ToUtcMidnight(end, brussels);
            query = query.Where(closure => closure.StartsAtUtc < endUtc);
        }

        var periods = await query
            .OrderBy(closure => closure.StartsAtUtc)
            .ThenBy(closure => closure.Id)
            .Select(closure => new ClosurePeriodDto(
                closure.Id,
                closure.StartsAtUtc,
                closure.EndsAtUtc,
                closure.Reason,
                closure.ActivityIds))
            .ToListAsync(ct);

        return ClosureResponse<IReadOnlyList<ClosurePeriodDto>>.Success(periods);
    }

    public async Task<ClosureResponse<ClosurePeriodDto>> CreateClosurePeriod(
        NewClosurePeriodDto newClosure, CancellationToken ct)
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

    public async Task<IReadOnlyList<ClosurePeriodResponse>> ListPublicAsync(int year, CancellationToken ct)
    {
        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
        var yearStartUtc = BelgianPublicHolidays.ToUtcMidnight(new DateOnly(year, 1, 1), brussels);
        var nextYearStartUtc = BelgianPublicHolidays.ToUtcMidnight(new DateOnly(year + 1, 1, 1), brussels);

        var periods = await db.ClosurePeriods
            .AsNoTracking()
            .Where(period => period.StartsAtUtc < nextYearStartUtc && period.EndsAtUtc > yearStartUtc)
            .OrderBy(period => period.StartsAtUtc)
            .Select(period => new ClosurePeriodResponse(
                period.Id, period.StartsAtUtc, period.EndsAtUtc, period.Reason))
            .ToListAsync(ct);

        return AddHolidays(year, periods);
    }

    public async Task<IReadOnlyList<ClosurePeriodResponse>> ListAdminAsync(int year, CancellationToken ct)
    {
        var periods = await db.ClosurePeriods
            .AsNoTracking()
            .OrderBy(period => period.StartsAtUtc)
            .Select(period => new ClosurePeriodResponse(
                period.Id, period.StartsAtUtc, period.EndsAtUtc, period.Reason))
            .ToListAsync(ct);

        return AddHolidays(year, periods);
    }

    public async Task<ClosureResponse<AdminClosurePeriodCreationResult>> CreateAdminAsync(
        CreateClosurePeriodRequest request, string managerId, CancellationToken ct)
    {
        if (request.StartsOn is not DateOnly startsOn || request.EndsOn is not DateOnly endsOn)
            return ClosureResponse<AdminClosurePeriodCreationResult>.Failure(ClosureError.InvalidDate);
        if (endsOn < startsOn)
            return ClosureResponse<AdminClosurePeriodCreationResult>.Failure(ClosureError.InvalidDate);
        if (endsOn == DateOnly.MaxValue)
            return ClosureResponse<AdminClosurePeriodCreationResult>.Failure(ClosureError.InvalidEndDate);

        var reason = request.Reason.Trim();
        if (reason.Length < 3)
            return ClosureResponse<AdminClosurePeriodCreationResult>.Failure(ClosureError.InvalidReason);

        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, brussels).DateTime);
        if (startsOn < today)
            return ClosureResponse<AdminClosurePeriodCreationResult>.Failure(ClosureError.CreationOverdue);

        var startsAtUtc = ToUtcMidnight(startsOn, brussels);
        var endsAtUtc = ToUtcMidnight(endsOn.AddDays(1), brussels);
        var period = await db.ClosurePeriods
            .SingleOrDefaultAsync(candidate =>
                candidate.StartsAtUtc == startsAtUtc
                && candidate.EndsAtUtc == endsAtUtc
                && candidate.Reason == reason, ct);
        var created = period is null;
        if (period is null)
        {
            period = new ClosurePeriod
            {
                StartsAtUtc = startsAtUtc,
                EndsAtUtc = endsAtUtc,
                Reason = reason
            };
            db.ClosurePeriods.Add(period);
            await db.SaveChangesAsync(ct);
        }

        var sessionIds = await db.Sessions
            .AsNoTracking()
            .Where(session => session.StartsAtUtc >= startsAtUtc
                && session.StartsAtUtc < endsAtUtc
                && session.StartsAtUtc > DateTimeOffset.UtcNow
                && session.CancellationReason == null
                && session.Status != SessionStatus.Cancelled)
            .OrderBy(session => session.StartsAtUtc)
            .Select(session => session.Id)
            .ToListAsync(ct);

        var cancellation = new CancelSessionRequest { Reason = $"Fermeture du centre : {reason}" };
        var cancelledSessionCount = 0;
        foreach (var sessionId in sessionIds)
        {
            var cancellationResult = await adminService.CancelSession(sessionId, cancellation, managerId, ct);
            if (cancellationResult == CancelSessionResult.Cancelled)
                cancelledSessionCount++;
        }

        var response = new CreateClosurePeriodResponse(ToResponse(period), cancelledSessionCount);
        return ClosureResponse<AdminClosurePeriodCreationResult>.Success(
            new AdminClosurePeriodCreationResult(response, created));
    }

    public async Task<ClosurePeriodResponse?> GetByIdAsync(int id, CancellationToken ct)
    {
        var period = await db.ClosurePeriods
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == id, ct);
        return period is null ? null : ToResponse(period);
    }

    private static IReadOnlyList<ClosurePeriodResponse> AddHolidays(
        int year, IReadOnlyList<ClosurePeriodResponse> periods)
    {
        var holidays = BelgianPublicHolidays.GetClosurePeriods(year)
            .Where(holiday => !periods.Any(period =>
                holiday.StartsAtUtc >= period.StartsAtUtc && holiday.StartsAtUtc < period.EndsAtUtc));
        return periods.Concat(holidays).OrderBy(period => period.StartsAtUtc).ToList();
    }

    private static ClosurePeriodResponse ToResponse(ClosurePeriod period) =>
        new(period.Id, period.StartsAtUtc, period.EndsAtUtc, period.Reason);

    private static DateTimeOffset ToUtcMidnight(DateOnly date, TimeZoneInfo zone)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localMidnight, zone));
    }
}
