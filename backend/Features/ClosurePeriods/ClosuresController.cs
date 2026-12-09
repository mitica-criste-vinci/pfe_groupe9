using Kineline.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Features.ClosurePeriods;

[ApiController]
[Route("api/closures")]
public sealed class ClosuresController(IClosurePeriodsService closurePeriodsService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetClosurePeriods(
        [FromQuery] ClosurePeriodFilters filters, CancellationToken ct)
    {
        return ToActionResult(await closurePeriodsService.GetClosurePeriods(filters, ct));
    }

    [HttpPost]
    [Authorize(Roles = nameof(AppRole.Etudiant))]
    public async Task<IActionResult> AddClosurePeriods(
        [FromBody] NewClosurePeriodDto closurePeriod, CancellationToken ct)
    {
        return ToActionResult(await closurePeriodsService.CreateClosurePeriod(closurePeriod, ct));
    }

    private IActionResult ToActionResult<T>(ClosureResponse<T> response) where T : class
    {
        return response.Error switch
        {
            ClosureError.None => Ok(response.Result),
            ClosureError.InvalidDate => Problem(statusCode: 400, title: "La fin doit être postérieure au début."),
            ClosureError.InvalidActivityId => Problem(statusCode: 400, title: "Une activité indiquée n’existe pas."),
            ClosureError.CreationOverdue => Problem(statusCode: 400, title: "La date de début ne peut pas être passée."),
            _ => throw new InvalidOperationException($"Unexpected closure error: {response.Error}")
        };
    }
}
