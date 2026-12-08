namespace Kineline.Api.Features.Email;

public sealed record ReservationEmailDetails(
    string RecipientEmail,
    string FirstName,
    string ActivityName,
    DateTimeOffset StartsAtUtc,
    int DurationMinutes,
    int PartySize,
    string PaymentMethod,
    string PaymentStatus);

public sealed record SessionCancellationEmailDetails(
    string RecipientEmail,
    string FirstName,
    string ActivityName,
    DateTimeOffset StartsAtUtc,
    int PartySize,
    string Reason);

public interface IEmailService
{
    Task SendReservationConfirmationAsync(ReservationEmailDetails details, CancellationToken ct);

    Task SendSessionCancellationAsync(SessionCancellationEmailDetails details, CancellationToken ct);

    Task SendInactivityReminderAsync(
        string recipientEmail,
        string firstName,
        DateTimeOffset lastAttendanceAtUtc,
        CancellationToken ct);
}
