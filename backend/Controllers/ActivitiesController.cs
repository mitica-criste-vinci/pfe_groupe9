using Kineline.Api.Filters;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/activities")]
public class ActivitiesController(IActivityService activityService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetActivities(CancellationToken ct)
    {
        return Ok(activityService.GetActivities(ct));
    }
    // TODO: add a activity schedule get - to show the current activity schedule in the acitvities landing page

    [HttpGet("{activityId}/schedules")]
    [ServiceFilter(typeof(RequireActivityFilter))]
    public async Task<IActionResult> GetActivitySchedule([FromRoute] int activityId, CancellationToken ct)
    {
        return Ok(activityService.GetActivitySchedules(activityId, ct));
    }
}