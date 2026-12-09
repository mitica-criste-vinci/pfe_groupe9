using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Features.ClosurePeriods;

[ApiController]
[Route("api/admin/closure-periods")]
[Authorize(Roles = "Gestionnaire")]
public sealed class AdminClosurePeriodsController(IClosurePeriodsService closurePeriodsService) : ControllerBase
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

        return Ok(await closurePeriodsService.ListAdminAsync(calendarYear, ct));
    }

    [HttpPost]
    public async Task<ActionResult<CreateClosurePeriodResponse>> Create(
        CreateClosurePeriodRequest request, CancellationToken ct)
    {
        var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (managerId is null) return Unauthorized();

        var result = await closurePeriodsService.CreateAdminAsync(request, managerId, ct);
        if (result.Error != ClosureError.None)
        {
            return result.Error switch
            {
                ClosureError.InvalidDate => BadRequest(new { message = "La date de fin doit être égale ou postérieure à la date de début." }),
                ClosureError.InvalidEndDate => BadRequest(new { message = "La date de fin choisie n’est pas valide." }),
                ClosureError.InvalidReason => BadRequest(new { message = "Le motif doit contenir au moins 3 caractères." }),
                ClosureError.CreationOverdue => BadRequest(new { message = "La date de début ne peut pas être dans le passé." }),
                _ => throw new InvalidOperationException($"Unexpected closure error: {result.Error}")
            };
        }

        var creation = result.Result!;
        return creation.Created
            ? CreatedAtAction(nameof(GetById), new { id = creation.Response.Period.Id }, creation.Response)
            : Ok(creation.Response);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ClosurePeriodResponse>> GetById(int id, CancellationToken ct)
    {
        var period = await closurePeriodsService.GetByIdAsync(id, ct);
        return period is null ? NotFound() : Ok(period);
    }
}
