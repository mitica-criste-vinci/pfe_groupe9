using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Features.Attendance;

public sealed record AttendanceSessionResponse(
    int SessionId,
    string ActivityName,
    string? CoachName,
    DateTimeOffset StartsAtUtc,
    int DurationMinutes,
    int ParticipantCount,
    IReadOnlyList<AttendanceParticipantResponse> Participants);

public sealed record AttendanceParticipantResponse(
    int ReservationId,
    string FirstName,
    string LastName,
    int PartySize,
    string? AttendanceStatus,
    DateTimeOffset? AttendanceMarkedAtUtc);

public sealed class SaveAttendanceRequest
{
    [Required]
    public List<AttendanceParticipantUpdate> Participants { get; init; } = [];
}

public sealed class AttendanceParticipantUpdate
{
    [Range(1, int.MaxValue)]
    public int ReservationId { get; init; }

    [Required]
    [RegularExpression("^(Present|Absent)$", ErrorMessage = "Le statut doit être Present ou Absent.")]
    public string Status { get; init; } = "";
}
