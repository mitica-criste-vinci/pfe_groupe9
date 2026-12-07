using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Features.SubscriptionExtensions;

[ApiController]
[Route("api/admin/extension-requests")]
[Authorize(Roles = "Gestionnaire")]
public sealed class AdminSubscriptionExtensionRequestsController(
    ISubscriptionExtensionRequestsService requestsService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetPending(CancellationToken ct) =>
        Ok(await requestsService.GetPending(ct));

    [HttpGet("{requestId:int}/certificate")]
    public async Task<IActionResult> GetCertificate(int requestId, CancellationToken ct)
    {
        var certificate = await requestsService.GetCertificate(requestId, ct);
        return certificate is null
            ? NotFound(new { message = "Certificat introuvable." })
            : File(certificate.Content, "application/pdf", certificate.FileName);
    }

    [HttpPost("{requestId:int}/approve")]
    public async Task<IActionResult> Approve(int requestId, CancellationToken ct)
    {
        var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (managerId is null) return Unauthorized();

        return ToReviewResult(await requestsService.Approve(requestId, managerId, ct));
    }

    [HttpPost("{requestId:int}/reject")]
    public async Task<IActionResult> Reject(
        int requestId, RejectExtensionRequest request, CancellationToken ct)
    {
        var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (managerId is null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest(new { message = "Précisez le motif du refus." });

        return ToReviewResult(await requestsService.Reject(requestId, managerId, request.Reason, ct));
    }

    private IActionResult ToReviewResult(ReviewExtensionRequestResult result) => result switch
    {
        ReviewExtensionRequestResult.NotFound => NotFound(new { message = "Demande introuvable." }),
        ReviewExtensionRequestResult.NotPending => Conflict(new { message = "Cette demande a déjà été traitée." }),
        _ => NoContent()
    };
}
