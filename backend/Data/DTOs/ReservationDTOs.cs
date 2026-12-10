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
    IReadOnlyList<ReservationSubscriptionOption> ValidSubscriptions,
    // Client connecté sans abonnement utilisable pour cette séance : pourquoi (aucun, expiré, plus de séance…).
    string? SubscriptionIssue = null);

public sealed class CreateReservationRequest
{
    public int SessionId { get; init; }
    public string PaymentMethod { get; init; } = "";
    public int? ClientSubscriptionId { get; init; }
    public int PartySize { get; init; } = 1;

    /// <summary>
    /// Personnes invitées par le client connecté (en plus de lui-même, qui réserve avec son abonnement).
    /// Elles sont payées en ligne, à l’unité ; PartySize est alors ignoré.
    /// </summary>
    public int InvitedCount { get; init; }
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
    int PartySize,
    int InvitedCount = 0,
    // Page de paiement des invités : la réservation n’est confirmée qu’une fois payée.
    string? CheckoutUrl = null,
    string? CheckoutSessionId = null);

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
    bool CancellationIsLate,
    int InvitedCount = 0,
    // Réservation en attente du paiement des invités : lien pour payer.
    string? CheckoutUrl = null,
    // Montant payé à l’unité pour cette réservation (séance sans abonnement, invités) : non remboursable si le client annule.
    int PaidUnitCents = 0);

public sealed record CancelMineResponse(bool CreditLost, string Message);
