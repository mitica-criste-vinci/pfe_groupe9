using Kineline.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Features.Closures;

[ApiController]
[Route("api/closures")]
public class ClosuresController(IClosuresService closuresService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetClosurePeriods([FromQuery] ClosurePeriodFilters filters,
        CancellationToken ct)
    {
        return ToActionResult(await closuresService.GetClosurePeriods(filters, ct));
    }

    [HttpPost]
    [Authorize(Roles = nameof(AppRole.Etudiant))]
    public async Task<IActionResult> AddClosurePeriods([FromBody] NewClosurePeriodDto closurePeriod,
        CancellationToken ct)
    {
        return ToActionResult(await closuresService.CreateClosurePeriod(closurePeriod, ct));
    }

    private IActionResult ToActionResult<T>(ClosureResponse<T> response) where T : class
    {
        return response.Error switch
        {
            ClosureError.None => Ok(response.Result),
            ClosureError.InvalidDate => Problem(statusCode: 400, title: "La fin doit être postérieure au début."),
            ClosureError.InvalidActivityId => Problem(statusCode: 400, title: "Une activité indiquée n’existe pas."),
            _ => throw new InvalidOperationException($"Unexpected closure error: {response.Error}")
        };
    }
}