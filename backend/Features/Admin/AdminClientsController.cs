using System.Security.Claims;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Gestionnaire")]
public class AdminClientsController(IAdminClientsService clientsService) : ControllerBase
{
    [HttpGet("clients/lookup")]
    public async Task<IActionResult> SearchClients([FromQuery] string? search, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(search) && search.Trim().Length < 2)
            return BadRequest(new { message = "La recherche doit contenir au moins 2 caractères." });

        return Ok(await clientsService.SearchClients(search ?? string.Empty, ct));
    }

    [HttpGet("clients/{userId}")]
    public async Task<IActionResult> GetClient(string userId, CancellationToken ct)
    {
        var client = await clientsService.GetClient(userId, ct);
        return client is null ? NotFound(new { message = "Client introuvable." }) : Ok(client);
    }

    [HttpPost("subscriptions/{subscriptionId:int}/extend")]
    public async Task<IActionResult> ExtendSubscription(
        int subscriptionId, ExtendSubscriptionRequest request, CancellationToken ct)
    {
        var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (managerId is null) return Unauthorized();
        if (request.Reason == "Other" && string.IsNullOrWhiteSpace(request.Comment))
            return BadRequest(new { message = "Précisez le motif dans le commentaire." });

        var result = await clientsService.ExtendSubscription(subscriptionId, request, managerId, ct);
        return result is null ? NotFound(new { message = "Abonnement introuvable." }) : Ok(result);
    }
}