using System.Security.Claims;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Gestionnaire")]
public class AdminController(IAdminService adminService) : ControllerBase
{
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
            AddParticipantResult.SessionCancelled => Conflict(new { message = "Cette séance est annulée." }),
            AddParticipantResult.SessionFull => Conflict(new { message = "Cette séance est complète." }),
            AddParticipantResult.AlreadyRegistered => Conflict(new { message = "Ce client est déjà inscrit à cette séance." }),
            AddParticipantResult.NoValidSubscription => Conflict(new { message = "Ce client n'a pas d'abonnement valable pour cette séance." }),
            AddParticipantResult.InvalidAmount => BadRequest(new { message = "Le montant encaissé doit être supérieur à zéro." }),
            _ => BadRequest(new { message = "Moyen de paiement invalide." })
        };
    }
}