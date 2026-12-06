using System.Security.Claims;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/reservations")]
public sealed class ReservationsController(IReservationsService reservationsService) : ControllerBase
{
    [Authorize]
    [HttpGet("mine")]
    public async Task<IActionResult> GetMine(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        return Ok(await reservationsService.GetMine(userId, ct));
    }

    [AllowAnonymous]
    [HttpGet("sessions/{sessionId:int}/options")]
    public async Task<IActionResult> GetOptions(int sessionId, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var options = await reservationsService.GetOptions(sessionId, userId, ct);
        return options is null
            ? NotFound(new { message = "Cette séance est introuvable." })
            : Ok(options);
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Create(
        CreateReservationRequest request, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await reservationsService.Create(request, userId, ct);
        if (result.Response is not null) return Ok(result.Response);

        return result.Error switch
        {
            CreateReservationError.SessionNotFound => NotFound(new { message = "Cette séance est introuvable." }),
            CreateReservationError.SessionUnavailable => Conflict(new { message = "Cette séance a été annulée." }),
            CreateReservationError.BookingClosed => Conflict(new { message = "Les réservations ferment 30 minutes avant le début de la séance." }),
            CreateReservationError.SessionFull => Conflict(new { message = "Cette séance est complète." }),
            CreateReservationError.AlreadyReserved => Conflict(new { message = "Vous avez déjà réservé cette séance." }),
            CreateReservationError.AccountInactive => Forbid(),
            CreateReservationError.NoValidSubscription => BadRequest(new { message = "Aucun abonnement valide avec crédit disponible ne correspond à cette séance." }),
            CreateReservationError.GuestDetailsRequired => BadRequest(new { message = "Un prénom, un nom et une adresse e-mail sont nécessaires pour réserver sans compte." }),
            CreateReservationError.InvalidPartySize => BadRequest(new { message = "Le nombre de personnes doit être compris entre 1 et 16." }),
            _ => BadRequest(new { message = "Le mode de réservation demandé n’est pas valide." })
        };
    }
}
