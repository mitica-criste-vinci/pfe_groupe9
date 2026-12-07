using Kineline.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.Attendance;

public sealed class AttendanceService(ApplicationDbContext db) : IAttendanceService
{
    private static readonly TimeZoneInfo KinelineTimeZone =
        TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    public async Task<AttendanceSessionResult> GetParticipantsAsync(int sessionId, CancellationToken ct)
    {
        var session = await db.Sessions
            .Where(item => item.Id == sessionId)
            .Select(item => new
            {
                item.Id,
                ActivityName = item.Activity.Name,
                item.CoachName,
                item.StartsAtUtc,
                item.DurationMinutes,
                item.Status,
                item.CancellationReason
            })
            .SingleOrDefaultAsync(ct);

        if (session is null) return new(AttendanceError.SessionNotFound);
        if (IsCancelled(session.Status, session.CancellationReason))
            return new(AttendanceError.SessionCancelled);
        if (!IsTodayAtKineline(session.StartsAtUtc))
            return new(AttendanceError.SessionNotToday);

        var participants = await db.Reservations
            .Where(reservation => reservation.SessionId == sessionId
                && reservation.CancelledAtUtc == null)
            .OrderBy(reservation => reservation.ReservedAtUtc)
            .ThenBy(reservation => reservation.Id)
            .Select(reservation => new AttendanceParticipantResponse(
                reservation.Id,
                reservation.User != null ? reservation.User.FirstName : reservation.GuestFirstName!,
                reservation.User != null ? reservation.User.LastName : reservation.GuestLastName!,
                reservation.PartySize,
                reservation.AttendanceStatus,
                reservation.AttendanceMarkedAtUtc))
            .ToListAsync(ct);

        return new(AttendanceError.None, new AttendanceSessionResponse(
            session.Id,
            session.ActivityName,
            session.CoachName,
            session.StartsAtUtc,
            session.DurationMinutes,
            participants.Sum(participant => participant.PartySize),
            participants));
    }

    public async Task<AttendanceError> SaveAsync(
        int sessionId,
        SaveAttendanceRequest request,
        string studentId,
        CancellationToken ct)
    {
        var session = await db.Sessions
            .Where(item => item.Id == sessionId)
            .Select(item => new { item.Status, item.CancellationReason, item.StartsAtUtc })
            .SingleOrDefaultAsync(ct);

        if (session is null) return AttendanceError.SessionNotFound;
        if (IsCancelled(session.Status, session.CancellationReason))
            return AttendanceError.SessionCancelled;
        if (!IsTodayAtKineline(session.StartsAtUtc))
            return AttendanceError.SessionNotToday;

        if (request.Participants.Select(item => item.ReservationId).Distinct().Count()
            != request.Participants.Count)
            return AttendanceError.ParticipantListChanged;

        var reservations = await db.Reservations
            .Where(reservation => reservation.SessionId == sessionId
                && reservation.CancelledAtUtc == null)
            .ToListAsync(ct);

        if (reservations.Count != request.Participants.Count
            || reservations.Any(reservation => request.Participants.All(
                item => item.ReservationId != reservation.Id)))
            return AttendanceError.ParticipantListChanged;

        var updates = request.Participants.ToDictionary(item => item.ReservationId);
        var markedAt = DateTimeOffset.UtcNow;
        foreach (var reservation in reservations)
        {
            reservation.AttendanceStatus = updates[reservation.Id].Status;
            reservation.AttendanceMarkedByUserId = studentId;
            reservation.AttendanceMarkedAtUtc = markedAt;
        }

        await db.SaveChangesAsync(ct);
        return AttendanceError.None;
    }

    private static bool IsTodayAtKineline(DateTimeOffset startsAtUtc)
    {
        var sessionDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(startsAtUtc, KinelineTimeZone).DateTime);
        var today = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, KinelineTimeZone).DateTime);
        return sessionDate == today;
    }

    private static bool IsCancelled(string status, string? reason) =>
        reason is not null
        || status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
        || status.Equals("Canceled", StringComparison.OrdinalIgnoreCase);
}
