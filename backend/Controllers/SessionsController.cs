using Kineline.Api.Data.DTOs;
using Kineline.Api.Filters;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/sessions")]
public class SessionsController(ISessionsService sessionsService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetSessions(
        [FromQuery] SessionFilters filters,
        CancellationToken ct)
    {
        var sessions = await sessionsService.GetSessions(filters, ct);
        return Ok(sessions);
    }

    [HttpGet("{activityId:int}")]
    [ServiceFilter(typeof(RequireActivityFilter))]
    public async Task<IActionResult> GetSessionsByActivity(
        [FromRoute] int activityId,
        [FromQuery] SessionFilters filters,
        CancellationToken ct)
    {
        var sessions = await sessionsService.GetSessions(filters with { ActivityId = activityId }, ct);
        return Ok(sessions);
    }

    [HttpGet("details/{sessionId:int}")]
    public async Task<IActionResult> GetSessionById(
        [FromRoute] int sessionId
    )
    {
        var session = await sessionsService.GetSessionById(sessionId);
        if (session == null) return NotFound();

        return Ok(session);
    }
}
