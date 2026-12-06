using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Kineline.Api.Billing;

internal static class BillingResults
{
    public static IActionResult ToActionResult<T>(this ControllerBase controller, BillingResult<T> result)
    {
        if (result.Error is null) return controller.Ok(result.Value);
        var body = new { message = result.Error.Message };
        return result.Error.Code switch
        {
            BillingErrorCode.NotFound => controller.NotFound(body),
            BillingErrorCode.Conflict => controller.Conflict(body),
            BillingErrorCode.Forbidden => controller.StatusCode(StatusCodes.Status403Forbidden, body),
            _ => controller.BadRequest(body)
        };
    }

    public static string? UserId(this ControllerBase controller) => controller.User.FindFirstValue(ClaimTypes.NameIdentifier);
}

/// <summary>Catalogue public des formules.</summary>
[ApiController]
[Route("api/plans")]
public sealed class PlansController(IBillingService billing) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetPlans([FromQuery] int? activityId, CancellationToken ct) =>
        Ok(await billing.GetPlans(activityId, ct));
}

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
