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

    [Authorize]
    [HttpDelete("{reservationId:int}")]
    public async Task<IActionResult> CancelMine(int reservationId, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var result = await reservationsService.CancelMine(reservationId, userId, ct);
        return result.Error switch
        {
            CancelMineError.NotFound => NotFound(new { message = "Réservation introuvable." }),
            CancelMineError.AlreadyCancelled => Conflict(new { message = "Cette réservation est déjà annulée." }),
            CancelMineError.SessionCancelled => Conflict(new { message = "Cette séance a déjà été annulée." }),
            CancelMineError.SessionAlreadyStarted => Conflict(new { message = "Cette séance a déjà commencé." }),
            _ => Ok(new CancelMineResponse(
                result.CreditLost,
                result.CreditLost
                    ? $"Réservation annulée hors délai (limite : {CancellationPolicy.FormatLocal(result.DeadlineUtc!.Value)}) : la séance reste décomptée de votre abonnement."
                    : "Réservation annulée."))
        };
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
            CreateReservationError.ClosurePeriod => Conflict(new { message = "Le centre est fermé à cette date, les réservations ne sont pas disponibles." }),
            CreateReservationError.SessionFull => Conflict(new { code = "session_full", message = "Les places demandées ne sont plus disponibles." }),
            CreateReservationError.AlreadyReserved => Conflict(new { message = "Vous avez déjà réservé cette séance. Retrouvez-la dans Mes réservations." }),
            CreateReservationError.AccountInactive => Forbid(),
            CreateReservationError.NoValidSubscription => BadRequest(new { message = result.Message ?? "Aucun abonnement valide avec crédit disponible ne correspond à cette séance." }),
            CreateReservationError.GuestDetailsRequired => BadRequest(new { message = "Un prénom, un nom et une adresse e-mail sont nécessaires pour réserver sans compte." }),
            CreateReservationError.InvalidPartySize => BadRequest(new { message = "Le nombre de personnes doit être compris entre 1 et 16." }),
            CreateReservationError.InvitationsRequireSubscription => BadRequest(new { message = "Pour inviter des personnes, connectez-vous et réservez votre place avec votre abonnement." }),
            _ => BadRequest(new { message = "Le mode de réservation demandé n’est pas valide." })
        };
    }
}
