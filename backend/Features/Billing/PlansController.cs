using Kineline.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

/// <summary>Catalogue public des formules.</summary>
[ApiController]
[Route("api/plans")]
public sealed class PlansController(IBillingService billing) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetPlans([FromQuery] int? activityId, CancellationToken ct) =>
        Ok(await billing.GetPlans(activityId, ct));
}
