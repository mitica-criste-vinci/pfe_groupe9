using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

/// <summary>Caisse de l’accueil (étudiants et gestionnaires).</summary>
[ApiController]
[Route("api/desk")]
[Authorize(Roles = BillingRoles.Staff)]
public sealed class DeskController(IBillingService billing, IDeskAccountService accounts) : ControllerBase
{
    [HttpGet("clients")]
    public async Task<IActionResult> SearchClients([FromQuery] string? search, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(search) || search.Trim().Length < 2)
            return BadRequest(new { message = "Tapez au moins 2 lettres du nom." });
        return Ok(await billing.SearchClients(search, ct));
    }

    /// <summary>Crée la fiche d’un client qui n’a pas encore de compte (ex. senior à l’accueil).</summary>
    [HttpPost("clients")]
    public async Task<IActionResult> CreateClient(DeskCreateClientRequest request, CancellationToken ct) =>
        this.ToActionResult(await accounts.CreateClient(request, ct));

    [HttpGet("clients/{userId}")]
    public async Task<IActionResult> GetClient(string userId, CancellationToken ct)
    {
        var overview = await billing.GetClientOverview(userId, ct);
        return overview is null ? NotFound(new { message = "Client introuvable." }) : Ok(overview);
    }

    [HttpPost("sales")]
    public async Task<IActionResult> Sell(DeskSaleRequest request, CancellationToken ct)
    {
        var staffId = this.UserId();
        if (staffId is null) return Unauthorized();
        return this.ToActionResult(await billing.SellAtDesk(staffId, request, ct));
    }

    [HttpPost("qr-checkouts")]
    public async Task<IActionResult> StartQrCheckout(StartQrCheckoutRequest request, CancellationToken ct)
    {
        var staffId = this.UserId();
        if (staffId is null) return Unauthorized();
        return this.ToActionResult(await billing.StartCheckout(request.UserId, request.PlanId, PaymentMethods.QrCode, staffId, ct));
    }

    [HttpPost("payments/{paymentId:int}/cancel")]
    public async Task<IActionResult> CancelPending(int paymentId, CancellationToken ct) =>
        this.ToActionResult(await billing.CancelPending(paymentId, ct));

    [HttpGet("summary")]
    [Authorize(Roles = BillingRoles.Managers)]
    public async Task<IActionResult> GetSummary([FromQuery] DateOnly? date, CancellationToken ct)
    {
        var brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, brussels).DateTime);
        return Ok(await billing.GetDailySummary(date ?? today, ct));
    }
}
