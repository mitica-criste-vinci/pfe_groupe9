using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

/// <summary>Espace client : mes abonnements et l’achat en ligne.</summary>
[ApiController]
[Route("api/billing")]
[Authorize]
public sealed class ClientBillingController(IBillingService billing) : ControllerBase
{
    [HttpGet("me")]
    public async Task<IActionResult> GetMine(CancellationToken ct)
    {
        var userId = this.UserId();
        if (userId is null) return Unauthorized();
        var overview = await billing.GetClientOverview(userId, ct);
        return overview is null ? NotFound() : Ok(overview);
    }

    [HttpPost("checkout")]
    public async Task<IActionResult> StartCheckout(StartCheckoutRequest request, CancellationToken ct)
    {
        var userId = this.UserId();
        if (userId is null) return Unauthorized();
        return this.ToActionResult(await billing.StartCheckout(userId, request.PlanId, PaymentMethods.Online, null, ct));
    }

    [HttpGet("payments/{paymentId:int}")]
    public async Task<IActionResult> GetPaymentStatus(int paymentId, CancellationToken ct)
    {
        var userId = this.UserId();
        if (userId is null) return Unauthorized();
        var isStaff = BillingRoles.Staff.Split(',').Any(User.IsInRole);
        return this.ToActionResult(await billing.GetPaymentStatus(paymentId, userId, isStaff, ct));
    }
}
