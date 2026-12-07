namespace Kineline.Api.Features.Attendance;

public enum AttendanceError
{
    None,
    SessionNotFound,
    SessionNotToday,
    SessionCancelled,
    ParticipantListChanged
}

public sealed record AttendanceSessionResult(
    AttendanceError Error,
    AttendanceSessionResponse? Session = null);

public interface IAttendanceService
{
    Task<AttendanceSessionResult> GetParticipantsAsync(int sessionId, CancellationToken ct);

    Task<AttendanceError> SaveAsync(
        int sessionId,
        SaveAttendanceRequest request,
        string studentId,
        CancellationToken ct);
}
