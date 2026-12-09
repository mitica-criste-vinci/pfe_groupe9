using System.Security.Claims;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.ClosurePeriods;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.Admin;

[ApiController]
[Route("api/admin/closure-periods")]
[Authorize(Roles = "Gestionnaire")]
public sealed class AdminClosurePeriodsController(
    ApplicationDbContext db,
    IAdminService adminService) : ControllerBase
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

        var periods = await db.ClosurePeriods
            .AsNoTracking()
            .OrderBy(period => period.StartsAtUtc)
            .Select(period => new ClosurePeriodResponse(
                period.Id, period.StartsAtUtc, period.EndsAtUtc, period.Reason))
            .ToListAsync(ct);
        var holidays = BelgianPublicHolidays.GetClosurePeriods(calendarYear)
            .Where(holiday => !periods.Any(period =>
                holiday.StartsAtUtc >= period.StartsAtUtc && holiday.StartsAtUtc < period.EndsAtUtc));
        return Ok(periods.Concat(holidays).OrderBy(period => period.StartsAtUtc).ToList());
    }

    [HttpPost]
    public async Task<ActionResult<CreateClosurePeriodResponse>> Create(
        CreateClosurePeriodRequest request, CancellationToken ct)
    {
        var startsOn = request.StartsOn!.Value;
        var endsOn = request.EndsOn!.Value;
        if (endsOn < startsOn)
            return BadRequest(new { message = "La date de fin doit être égale ou postérieure à la date de début." });
        if (endsOn == DateOnly.MaxValue)
            return BadRequest(new { message = "La date de fin choisie n’est pas valide." });
        if (request.Reason.Trim().Length < 3)
            return BadRequest(new { message = "Le motif doit contenir au moins 3 caractères." });

        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, brussels).DateTime);
        if (startsOn < today)
            return BadRequest(new { message = "La date de début ne peut pas être dans le passé." });

        var startsAtUtc = ToUtcMidnight(startsOn, brussels);
        var endsAtUtc = ToUtcMidnight(endsOn.AddDays(1), brussels);
        var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (managerId is null) return Unauthorized();

        var reason = request.Reason.Trim();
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
                && session.Status != "Cancelled"
                && session.Status != "Canceled")
            .OrderBy(session => session.StartsAtUtc)
            .Select(session => session.Id)
            .ToListAsync(ct);

        var cancellation = new CancelSessionRequest
        {
            Reason = $"Fermeture du centre : {request.Reason.Trim()}"
        };
        var cancelledSessionCount = 0;
        foreach (var sessionId in sessionIds)
        {
            var cancellationResult = await adminService.CancelSession(sessionId, cancellation, managerId, ct);
            if (cancellationResult == CancelSessionResult.Cancelled)
                cancelledSessionCount++;
        }

        var response = ToResponse(period);
        var result = new CreateClosurePeriodResponse(response, cancelledSessionCount);
        return created
            ? CreatedAtAction(nameof(GetById), new { id = period.Id }, result)
            : Ok(result);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ClosurePeriodResponse>> GetById(int id, CancellationToken ct)
    {
        var period = await db.ClosurePeriods
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == id, ct);
        return period is null ? NotFound() : Ok(ToResponse(period));
    }

    private static ClosurePeriodResponse ToResponse(ClosurePeriod period) =>
        new(period.Id, period.StartsAtUtc, period.EndsAtUtc, period.Reason);

    private static DateTimeOffset ToUtcMidnight(DateOnly date, TimeZoneInfo zone)
    {
        var localMidnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localMidnight, zone));
    }
}
