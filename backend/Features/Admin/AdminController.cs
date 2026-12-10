using System.Security.Claims;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/admin")]
// Gestion des participants : étudiants et gestionnaires (inscription d’un client après une vente en caisse).
[Authorize(Roles = "Etudiant,Gestionnaire")]
public class AdminController(IAdminService adminService) : ControllerBase
{
    [Authorize(Roles = "Gestionnaire")]
    [HttpGet("ping")]
    public IActionResult Ping() => Ok(new { message = "Accès gestionnaire autorisé." });

    [HttpGet("sessions/{sessionId:int}/participants")]
    public async Task<IActionResult> GetSessionParticipants(int sessionId, CancellationToken ct)
    {
        var result = await adminService.GetSessionParticipants(sessionId, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpDelete("reservations/{reservationId:int}")]
    public async Task<IActionResult> RemoveParticipant(
        int reservationId, [FromQuery] bool restoreCredit = true, CancellationToken ct = default)
    {
        var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (managerId is null) return Unauthorized();

        var result = await adminService.RemoveParticipant(reservationId, restoreCredit, managerId, ct);
        return result switch
        {
            RemoveParticipantResult.NotFound => NotFound(),
            RemoveParticipantResult.AlreadyCancelled => Conflict(new { message = "Cette réservation est déjà annulée." }),
            RemoveParticipantResult.NotGuestReservation => Conflict(new
            {
                message = "Utilisez l'action d'annulation pour une réservation client."
            }),
            _ => NoContent()
        };
    }

    [HttpPost("reservations/{reservationId:int}/cancel")]
    public async Task<IActionResult> CancelClientReservation(
        int reservationId, CancellationToken ct)
    {
        var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (managerId is null) return Unauthorized();

        var result = await adminService.CancelClientReservation(reservationId, managerId, ct);
        return result switch
        {
            CancelClientReservationResult.NotFound => NotFound(),
            CancelClientReservationResult.NotClientReservation => Conflict(new
            {
                message = "Cette réservation ne correspond pas à un client avec compte."
            }),
            CancelClientReservationResult.AlreadyCancelled => Conflict(new
            {
                message = "Cette réservation est déjà annulée."
            }),
            CancelClientReservationResult.SessionCancelled => Conflict(new
            {
                message = "Cette séance est déjà annulée."
            }),
            CancelClientReservationResult.SessionAlreadyStarted => Conflict(new
            {
                message = "Cette séance a déjà commencé."
            }),
            _ => NoContent()
        };
    }

    // Annuler toute une séance reste une décision du gestionnaire.
    [Authorize(Roles = "Gestionnaire")]
    [HttpPost("sessions/{sessionId:int}/cancel")]
    public async Task<IActionResult> CancelSession(
        int sessionId, CancelSessionRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 3)
            return BadRequest(new { message = "Indique un motif d’au moins 3 caractères." });

        var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (managerId is null) return Unauthorized();

        var result = await adminService.CancelSession(sessionId, request, managerId, ct);
        return result switch
        {
            CancelSessionResult.NotFound => NotFound(new { message = "Séance introuvable." }),
            CancelSessionResult.AlreadyCancelled => Conflict(new { message = "Cette séance est déjà annulée." }),
            CancelSessionResult.AlreadyStarted => Conflict(new { message = "Cette séance a déjà commencé." }),
            _ => NoContent()
        };
    }

    [HttpGet("clients")]
    public async Task<IActionResult> SearchClients(
        [FromQuery] string? search, [FromQuery] int sessionId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(search) || search.Trim().Length < 2)
            return BadRequest(new { message = "La recherche doit contenir au moins 2 caractères." });

        var result = await adminService.SearchClients(search, sessionId, ct);
        return result is null ? NotFound(new { message = "Séance introuvable." }) : Ok(result);
    }

    [HttpPost("sessions/{sessionId:int}/participants")]
    public async Task<IActionResult> AddParticipant(
        int sessionId, AddParticipantRequest request, CancellationToken ct)
    {
        var managerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (managerId is null) return Unauthorized();

        var outcome = await adminService.AddParticipant(sessionId, request, managerId, ct);
        return outcome.Result switch
        {
            AddParticipantResult.Added => Created(
                $"/api/admin/sessions/{sessionId}/participants",
                new AddParticipantResponse(outcome.ReservationId!.Value)),
            AddParticipantResult.SessionNotFound => NotFound(new { message = "Séance introuvable." }),
            AddParticipantResult.ClientNotFound => NotFound(new { message = "Client introuvable." }),
            AddParticipantResult.ClosurePeriod => Conflict(new { message = "Le centre est fermé à cette date." }),
            AddParticipantResult.SessionCancelled => Conflict(new { message = "Cette séance est annulée." }),
            AddParticipantResult.SessionFull => Conflict(new { message = "Cette séance est complète." }),
            AddParticipantResult.AlreadyRegistered => Conflict(new { message = "Ce client est déjà inscrit à cette séance." }),
            AddParticipantResult.NoValidSubscription => Conflict(new { message = "Ce client n'a pas d'abonnement valable pour cette séance." }),
            AddParticipantResult.InvalidAmount => BadRequest(new { message = "Le montant encaissé doit être supérieur à zéro." }),
            _ => BadRequest(new { message = "Moyen de paiement invalide." })
        };
    }
}
