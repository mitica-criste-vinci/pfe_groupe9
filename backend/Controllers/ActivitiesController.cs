using Kineline.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/activities")]
public class ActivitiesController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetActivities(CancellationToken ct)
    {
        var activities = await db.Activities
            .OrderBy(activity => activity.Name)
            .Select(activity => new { activity.Id, activity.Name })
            .ToListAsync(ct);

        return Ok(activities);
    }
}
