using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/courses")]
public sealed class CoursesController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new[]
    {
        new Course(1, "Aquabike", "Lundi", "18:30", 12, 8),
        new Course(2, "Aquagym", "Mardi", "09:45", 10, 4),
        new Course(3, "Aquapower", "Jeudi", "18:30", 12, 6)
    });

    private sealed record Course(int Id, string Activity, string Day, string StartTime, int Capacity, int Reserved);
}
