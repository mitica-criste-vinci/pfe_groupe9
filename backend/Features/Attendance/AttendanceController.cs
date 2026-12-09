using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kineline.Api.Features.Attendance;

[ApiController]
[Route("api/attendance/sessions")]
[Authorize(Roles = "Etudiant")]
public sealed class AttendanceController(IAttendanceService attendanceService) : ControllerBase
{
    [HttpGet("{sessionId:int}/participants")]
    public async Task<IActionResult> GetParticipants(int sessionId, CancellationToken ct)
    {
        var result = await attendanceService.GetParticipantsAsync(sessionId, ct);
        return result.Error switch
        {
            AttendanceError.None => Ok(result.Session),
            AttendanceError.SessionNotFound => NotFound(new { message = "Séance introuvable." }),
            AttendanceError.SessionNotToday => Conflict(new { message = "La prise des présences est limitée aux séances du jour." }),
            AttendanceError.SessionCancelled => Conflict(new { message = "Cette séance est annulée." }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPut("{sessionId:int}")]
    public async Task<IActionResult> Save(
        int sessionId, SaveAttendanceRequest request, CancellationToken ct)
    {
        var studentId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (studentId is null) return Unauthorized();

        var result = await attendanceService.SaveAsync(sessionId, request, studentId, ct);
        return result switch
        {
            AttendanceError.None => NoContent(),
            AttendanceError.SessionNotFound => NotFound(new { message = "Séance introuvable." }),
            AttendanceError.SessionNotToday => Conflict(new { message = "La prise des présences est limitée aux séances du jour." }),
            AttendanceError.SessionCancelled => Conflict(new { message = "Cette séance est annulée." }),
            AttendanceError.ParticipantListChanged => Conflict(new { message = "La liste des inscrits a changé. Rechargez la page avant d’enregistrer." }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }
}
