using Kineline.Api.Configuration;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Kineline.Api.Controllers;

/// <summary>
/// Page de paiement publique (comme une page Stripe Checkout) : accessible sans compte
/// pour qu’un proche puisse payer en scannant le QR code. L’identifiant de session est le secret.
/// </summary>
[ApiController]
[Route("api/checkout")]
[AllowAnonymous]
public sealed class CheckoutController(IBillingService billing, IOptions<PaymentOptions> options) : ControllerBase
{
    [HttpGet("{sessionId}")]
    public async Task<IActionResult> Get(string sessionId, CancellationToken ct)
    {
        var info = await billing.GetCheckout(sessionId, ct);
        return info is null ? NotFound(new { message = "Ce lien de paiement n’existe pas." }) : Ok(info);
    }

    /// <summary>Simulation du prestataire. Avec Stripe, ce rôle est tenu par le webhook signé.</summary>
    [HttpPost("{sessionId}/complete")]
    public async Task<IActionResult> Complete(string sessionId, CompleteCheckoutRequest request, CancellationToken ct)
    {
        if (!string.Equals(options.Value.Provider, "Fake", StringComparison.OrdinalIgnoreCase)) return NotFound();
        return this.ToActionResult(await billing.CompleteCheckout(sessionId, request.Succeeded, request.Instrument, ct));
    }
}
