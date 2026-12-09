using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Features.SubscriptionExtensions;

[ApiController]
[Route("api/billing/extension-requests")]
[Authorize]
public sealed class ClientSubscriptionExtensionRequestsController(
    ISubscriptionExtensionRequestsService requestsService) : ControllerBase
{
    [HttpGet("mine")]
    public async Task<IActionResult> GetMine(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return userId is null ? Unauthorized() : Ok(await requestsService.GetMine(userId, ct));
    }

    [HttpPost("{subscriptionId:int}")]
    [RequestSizeLimit(5_500_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5_500_000)]
    public async Task<IActionResult> Create(
        int subscriptionId, [FromForm] CreateExtensionRequest request, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Unauthorized();

        var result = await requestsService.Create(subscriptionId, userId, request, ct);
        return result switch
        {
            CreateExtensionRequestResult.Created => StatusCode(StatusCodes.Status201Created),
            CreateExtensionRequestResult.SubscriptionNotFound => NotFound(new { message = "Abonnement introuvable." }),
            CreateExtensionRequestResult.SubscriptionNotEligible => Conflict(new
            {
                message = "Une demande n'est possible que pour un abonnement actif avec des séances restantes ou un abonnement expiré."
            }),
            CreateExtensionRequestResult.InvalidCategory => BadRequest(new { message = "Catégorie de demande invalide." }),
            CreateExtensionRequestResult.InvalidDateRange => BadRequest(new { message = "La période doit durer entre 1 et 365 jours." }),
            CreateExtensionRequestResult.CertificateRequired => BadRequest(new { message = "Joignez votre certificat médical au format PDF." }),
            CreateExtensionRequestResult.CertificateNotAllowed => BadRequest(new { message = "Un certificat ne peut être joint qu'à une demande médicale." }),
            CreateExtensionRequestResult.InvalidCertificate => BadRequest(new { message = "Le certificat doit être un fichier PDF valide de 5 Mo maximum." }),
            _ => Conflict(new { message = "Une demande est déjà en attente pour cet abonnement." })
        };
    }
}
