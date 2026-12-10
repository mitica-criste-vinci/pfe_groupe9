using Kineline.Api.Data.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Features.Admin;

[ApiController]
[Route("api/admin/statistics")]
[Authorize(Roles = "Gestionnaire")]
public sealed class AdminStatisticsController(IAdminStatisticsService statisticsService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AdminStatisticsResponse>> Get(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int? activityId,
        CancellationToken ct)
    {
        if (fromDate is null || toDate is null)
            return BadRequest(new { message = "Les dates de début et de fin sont obligatoires." });
        if (fromDate > toDate)
            return BadRequest(new { message = "La date de début doit précéder ou égaler la date de fin." });
        if (fromDate.Value.Year < 1900 || toDate.Value.Year > 9998)
            return BadRequest(new { message = "Les dates doivent être comprises entre 1900 et 9998." });
        if (toDate == DateOnly.MaxValue)
            return BadRequest(new { message = "La date de fin demandée n’est pas valide." });
        if (activityId is < 1)
            return BadRequest(new { message = "L’activité sélectionnée n’est pas valide." });

        var statistics = await statisticsService.GetStatistics(
            fromDate.Value, toDate.Value, activityId, ct);
        return Ok(statistics);
    }

    [HttpGet("clients/{userId}")]
    public async Task<ActionResult<ClientStatisticsResponse>> GetClient(string userId, CancellationToken ct)
    {
        var statistics = await statisticsService.GetClientStatistics(userId, ct);
        return statistics is null ? NotFound(new { message = "Client introuvable." }) : Ok(statistics);
    }
}
