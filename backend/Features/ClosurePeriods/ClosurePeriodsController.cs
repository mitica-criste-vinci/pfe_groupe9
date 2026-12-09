using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Features.ClosurePeriods;

[ApiController]
[Route("api/closure-periods")]
[AllowAnonymous]
public sealed class ClosurePeriodsController(IClosurePeriodsService closurePeriodsService) : ControllerBase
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

        return Ok(await closurePeriodsService.ListPublicAsync(calendarYear, ct));
    }
}
