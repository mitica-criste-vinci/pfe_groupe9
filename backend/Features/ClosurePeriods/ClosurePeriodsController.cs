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
    public async Task<ActionResult<IReadOnlyList<ClosurePeriodResponse>>> List(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var periods = await db.ClosurePeriods
            .AsNoTracking()
            .Where(period => period.EndsAtUtc > now)
            .OrderBy(period => period.StartsAtUtc)
            .Select(period => new ClosurePeriodResponse(
                period.Id, period.StartsAtUtc, period.EndsAtUtc, period.Reason))
            .ToListAsync(ct);
        return Ok(periods);
    }
}
