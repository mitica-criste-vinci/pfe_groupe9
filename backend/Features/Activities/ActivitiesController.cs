using Kineline.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

// List activities
[ApiController]
[Route("api/activities")]
public class ActivitiesController(IActivityService activityService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetActivities(CancellationToken ct)
    {
        return Ok(await activityService.GetActivities(ct));
    }

    [HttpGet("{activityId}")]
    public async Task<IActionResult> GetFullActivityById([FromRoute] int activityId, CancellationToken ct)
    {
        var activity = await activityService.GetFullActivityById(activityId, ct);
        return activity is null
            ? Problem(statusCode: StatusCodes.Status404NotFound, title: "L’activité indiquée n’existe pas.")
            : Ok(activity);
    }
}