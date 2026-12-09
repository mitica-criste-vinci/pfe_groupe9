using Kineline.Api.Data.Entities;
namespace Kineline.Api.Data.DTOs;

public sealed record ReservationSubscriptionOption(
    int Id,
    string PlanName,
    int CreditsRemaining,
    DateTimeOffset ExpiresAtUtc);

public sealed record ReservationOptionsResponse(
    int SessionId,
    string ActivityName,
    DateTimeOffset StartsAtUtc,
    int DurationMinutes,
    int Capacity,
    int ReservedCount,
    SessionStatus Status,
    string? CancellationReason,
    int OneShotPriceCents,
    IReadOnlyList<ReservationSubscriptionOption> ValidSubscriptions);

public sealed class CreateReservationRequest
{
    public int SessionId { get; init; }
    public string PaymentMethod { get; init; } = "";
    public int? ClientSubscriptionId { get; init; }
    public int PartySize { get; init; } = 1;
    public string? GuestFirstName { get; init; }
    public string? GuestLastName { get; init; }
    public string? GuestEmail { get; init; }
}

public sealed record CreateReservationResponse(
    int ReservationId,
    int SessionId,
    string PaymentMethod,
    string PaymentStatus,
    int AmountCents,
    int? CreditsRemaining,
    int PartySize);

public sealed record MyReservationResponse(
    int ReservationId,
    int SessionId,
    string ActivityName,
    DateTimeOffset StartsAtUtc,
    int DurationMinutes,
    int PartySize,
    bool UsesSubscription,
    string Status,
    DateTimeOffset? CancelledAtUtc,
    string? AttendanceStatus,
    DateTimeOffset CancellationDeadlineUtc,
    bool CanCancel,
    // Date limite dépassée : annuler libère la place mais la séance reste décomptée.
    bool CancellationIsLate);

public sealed record CancelMineResponse(bool CreditLost, string Message);
