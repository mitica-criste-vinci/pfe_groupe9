using Kineline.Api.Data;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/health")]
public sealed class HealthController(ApplicationDbContext database) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var connected = await database.Database.CanConnectAsync(cancellationToken);
        return Ok(new
        {
            status = connected ? "ok" : "degraded",
            message = "L’API Kineline répond.",
            database = connected ? "connectée" : "indisponible"
        });
    }
}
