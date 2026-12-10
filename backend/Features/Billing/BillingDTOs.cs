using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Data.DTOs;

public sealed record PlanDto(
    int Id,
    int ActivityId,
    string ActivityName,
    string Name,
    int CreditsGranted,
    int ValidityDays,
    int PriceCents,
    int PricePerSessionCents,
    // Formule combinée : seconde activité (ActivityName vaut alors « Aquabike + Aquapower »).
    int? SecondaryActivityId = null,
    // Prévente : l’activité est lancée (ou le combiné sort) à cette date, l’abonnement commencera alors.
    DateOnly? StartsOn = null,
    // Nouveauté à mettre en avant (créée ou sortie depuis moins de 30 jours, ou sortie à venir).
    bool IsNew = false);

public sealed record SubscriptionDto(
    int Id,
    int PlanId,
    string PlanName,
    int ActivityId,
    string ActivityName,
    int CreditsGranted,
    int CreditsRemaining,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset ExpiresAtUtc,
    string State,
    int? PaidAmountCents,
    DateTimeOffset? PaidAtUtc,
    string? PaymentMethod,
    // Séances passées (ou annulées hors délai) : crédits consommés.
    int CreditsUsed,
    // Séances réservées à venir.
    int CreditsReserved,
    // Acheté par anticipation : son début dépend des réservations du précédent.
    bool IsAnticipated,
    // Combiné : seconde activité et détail des séances par activité (null pour un abonnement simple).
    int? SecondaryActivityId = null,
    IReadOnlyList<ActivityCreditsDto>? Parts = null);

// Séances d’un combiné pour une de ses activités.
public sealed record ActivityCreditsDto(
    int ActivityId,
    string ActivityName,
    int CreditsGranted,
    int CreditsUsed,
    int CreditsReserved,
    int CreditsRemaining);

/// <summary>Peut-on acheter une formule de cette activité maintenant ?</summary>
public sealed record PurchaseAvailabilityDto(
    int ActivityId,
    bool CanBuy,
    // L’achat prolongera l’abonnement en cours (abonnement anticipé).
    bool Anticipated,
    DateTimeOffset? AvailableFromUtc,
    string? Message,
    // Renseigné pour l’achat d’un combiné (ActivityId = activité principale).
    int? SecondaryActivityId = null);

public sealed record PaymentDto(
    int Id,
    string? PlanName,
    string? ActivityName,
    int AmountCents,
    string Method,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? PaidAtUtc,
    string? ClientName,
    string? RecordedByName,
    string? FailureReason);

public sealed record ClientSummaryDto(string Id, string FirstName, string LastName, string Email);

public sealed record ClientBillingOverview(
    ClientSummaryDto Client,
    IReadOnlyList<SubscriptionDto> Subscriptions,
    IReadOnlyList<PaymentDto> Payments,
    IReadOnlyList<PurchaseAvailabilityDto> Purchase);

public sealed record DeskClientDto(
    string Id,
    string FirstName,
    string LastName,
    string Email,
    IReadOnlyList<SubscriptionDto> ActiveSubscriptions);

public sealed record StartCheckoutRequest(int PlanId);

public sealed record StartQrCheckoutRequest(string UserId, int PlanId);

public sealed record CheckoutStartedDto(int PaymentId, string SessionId, string CheckoutUrl, DateTimeOffset ExpiresAtUtc);

public sealed record CheckoutInfoDto(
    string SessionId,
    int PaymentId,
    string Status,
    string Method,
    int AmountCents,
    string PlanName,
    string ActivityName,
    int CreditsGranted,
    int ValidityDays,
    string ClientDisplayName,
    DateTimeOffset? ExpiresAtUtc,
    string? FailureReason,
    // « Subscription » : achat d’un abonnement ; « Reservation » : paiement des invités d’une réservation.
    string Kind = CheckoutKinds.Subscription,
    DateTimeOffset? SessionStartsAtUtc = null,
    int? SessionDurationMinutes = null);

public static class CheckoutKinds
{
    public const string Subscription = "Subscription";
    public const string Reservation = "Reservation";
    /// <summary>Séance réservée sans abonnement et payée en ligne à l’unité.</summary>
    public const string SingleSession = "SingleSession";
}

public sealed record CompleteCheckoutRequest(bool Succeeded, string? Instrument);

public sealed record PaymentStatusDto(
    int PaymentId,
    string Status,
    string Method,
    int AmountCents,
    DateTimeOffset? PaidAtUtc,
    string? FailureReason,
    SubscriptionDto? Subscription);

public sealed record DeskSaleRequest(string UserId, int PlanId, string Method, int? CashReceivedCents);

public sealed record DeskSaleResponse(PaymentDto Payment, SubscriptionDto Subscription, int? ChangeDueCents);

public sealed record SummaryLineDto(string Label, int Count, int TotalCents);

public sealed record DailySummaryDto(
    DateOnly Date,
    int Count,
    int TotalCents,
    IReadOnlyList<SummaryLineDto> ByMethod,
    IReadOnlyList<SummaryLineDto> ByStaff,
    IReadOnlyList<PaymentDto> Payments);

public enum BillingErrorCode { NotFound, Invalid, Conflict, Forbidden }

public sealed record BillingError(BillingErrorCode Code, string Message);

public sealed record BillingResult<T>(T? Value, BillingError? Error)
{
    public static BillingResult<T> Ok(T value) => new(value, null);
    public static BillingResult<T> Fail(BillingErrorCode code, string message) => new(default, new BillingError(code, message));
}

/// <summary>Création d’un compte client à l’accueil (ex. senior qui n’est pas passé par le site).</summary>
public sealed class DeskCreateClientRequest
{
    [Required, StringLength(100, MinimumLength = 1)] public string FirstName { get; init; } = "";
    [Required, StringLength(100, MinimumLength = 1)] public string LastName { get; init; } = "";
    [Required] public DateOnly? BirthDate { get; init; }
    [Required, StringLength(300, MinimumLength = 5)] public string Address { get; init; } = "";
    /// <summary>Obligatoire : tous les comptes sont identiques, qu’ils soient créés en ligne ou à l’accueil.</summary>
    [Required, EmailAddress, StringLength(256)] public string Email { get; init; } = "";
    [Phone, StringLength(30)] public string? Phone { get; init; }
}

/// <param name="TemporaryPassword">Donné une seule fois, à remettre au client.</param>
public sealed record DeskClientCreatedDto(DeskClientDto Client, string Login, string TemporaryPassword);
