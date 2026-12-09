using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.ClosurePeriods;

[ApiController]
[Route("api/closure-periods")]
[AllowAnonymous]
public sealed class ClosurePeriodsController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ClosurePeriodResponse>>> List(
        [FromQuery] int? year, CancellationToken ct)
    {
        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
        var currentLocalYear = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, brussels).Year;
        var calendarYear = year ?? currentLocalYear;
        if (!BelgianPublicHolidays.IsSupportedYear(calendarYear))
            return BadRequest(new { message = "L’année demandée doit être comprise entre 1900 et 9998." });

        var yearStartUtc = BelgianPublicHolidays.ToUtcMidnight(new DateOnly(calendarYear, 1, 1), brussels);
        var nextYearStartUtc = BelgianPublicHolidays.ToUtcMidnight(new DateOnly(calendarYear + 1, 1, 1), brussels);
        var periods = await db.ClosurePeriods
            .AsNoTracking()
            .Where(period => period.StartsAtUtc < nextYearStartUtc && period.EndsAtUtc > yearStartUtc)
            .OrderBy(period => period.StartsAtUtc)
            .Select(period => new ClosurePeriodResponse(
                period.Id, period.StartsAtUtc, period.EndsAtUtc, period.Reason))
            .ToListAsync(ct);

        var holidays = BelgianPublicHolidays.GetClosurePeriods(calendarYear)
            .Where(holiday => !periods.Any(period =>
                holiday.StartsAtUtc >= period.StartsAtUtc && holiday.StartsAtUtc < period.EndsAtUtc));
        return Ok(periods.Concat(holidays).OrderBy(period => period.StartsAtUtc).ToList());
    }
}
