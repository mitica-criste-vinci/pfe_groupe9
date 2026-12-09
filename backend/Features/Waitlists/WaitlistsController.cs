using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Features.Waitlists;

[Authorize]
[ApiController]
[Route("api/waitlists")]
public sealed class WaitlistsController(IWaitlistsService waitlists) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("mine")]
    public async Task<IActionResult> GetMine(CancellationToken ct) =>
        Ok(await waitlists.GetMine(UserId, ct));

    [HttpPost]
    public async Task<IActionResult> Join(JoinWaitlistRequest request, CancellationToken ct) =>
        Result(await waitlists.Join(UserId, request, ct));

    [HttpPost("{id:int}/restore")]
    public async Task<IActionResult> Restore(int id, CancellationToken ct) =>
        Result(await waitlists.Restore(UserId, id, ct));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct) =>
        await waitlists.Cancel(UserId, id, ct) ? NoContent() :
            Conflict(new { message = "Cette inscription n’est plus en attente. Actualisez vos réservations." });

    private IActionResult Result(string? error) =>
        error is null ? NoContent() : Conflict(new { message = error });
}
