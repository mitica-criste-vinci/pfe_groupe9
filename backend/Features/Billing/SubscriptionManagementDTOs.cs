using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Data.DTOs;

public sealed record PlanAdminDto(
    int Id, int ActivityId, string Name, int CreditsGranted, int ValidityDays, int PriceCents,
    bool IsActive, int SoldCount, int ActiveCount,
    // Formule combinée : seconde activité (les séances sont partagées moitié-moitié).
    int? SecondaryActivityId = null,
    DateOnly? AvailableFrom = null);

public sealed record ActivityAdminDto(
    int Id, string Name, bool IsActive, IReadOnlyList<PlanAdminDto> Plans,
    string Slug = "", string Summary = "", string Description = "",
    IReadOnlyList<ScheduleAdminDto>? Schedules = null,
    DateOnly? StartsOn = null,
    PresentationDto? Presentation = null,
    // Brouillon en cours, pas encore publié (visible en aperçu par le gestionnaire seulement).
    PresentationDto? PresentationDraft = null);

/// <summary>Créneau hebdomadaire : les séances sont générées chaque semaine à partir de lui.</summary>
public sealed record ScheduleAdminDto(
    int Id, int ActivityId, DayOfWeek DayOfWeek, string StartTime, int DurationMinutes, int Capacity, string? CoachName);

public sealed class ActivityRequest
{
    [Required, StringLength(60, MinimumLength = 2)]
    public string Name { get; init; } = "";
    [StringLength(200)]
    public string Summary { get; init; } = "";
    [StringLength(1000)]
    public string Description { get; init; } = "";
    public bool IsActive { get; init; } = true;
    /// <summary>Lancement de l’activité ; null : disponible tout de suite.</summary>
    public DateOnly? StartsOn { get; init; }
}

public sealed class PlanRequest
{
    public int ActivityId { get; init; }
    // Renseignée pour une formule combinée.
    public int? SecondaryActivityId { get; init; }
    [Required, StringLength(80, MinimumLength = 2)]
    public string Name { get; init; } = "";
    [Range(2, 200, ErrorMessage = "Une formule compte au moins 2 séances : une séance isolée se réserve puis se paie à l’unité.")]
    public int CreditsGranted { get; init; }
    [Range(1, 730)]
    public int ValidityDays { get; init; }
    [Range(100, 1_000_000)]
    public int PriceCents { get; init; }
    public bool IsActive { get; init; } = true;
    /// <summary>Mise en vente à partir de cette date ; null : tout de suite.</summary>
    public DateOnly? AvailableFrom { get; init; }
}

/// <summary>
/// Création d’une activité : elle doit arriver avec au moins une formule et au moins un créneau
/// hebdomadaire, sinon les clients ne pourraient ni l’acheter ni la réserver.
/// </summary>
public sealed class CreateActivityRequest
{
    [Required, StringLength(60, MinimumLength = 2)]
    public string Name { get; init; } = "";
    [Required, StringLength(200, MinimumLength = 2)]
    public string Summary { get; init; } = "";
    [StringLength(1000)]
    public string Description { get; init; } = "";
    /// <summary>Lancement de l’activité ; null : disponible tout de suite.</summary>
    public DateOnly? StartsOn { get; init; }
    public List<NewActivityPlanRequest> Plans { get; init; } = [];
    public List<ScheduleRequest> Schedules { get; init; } = [];
}

public sealed class NewActivityPlanRequest
{
    [Required, StringLength(80, MinimumLength = 2)]
    public string Name { get; init; } = "";
    [Range(2, 200, ErrorMessage = "Une formule compte au moins 2 séances : une séance isolée se réserve puis se paie à l’unité.")]
    public int CreditsGranted { get; init; }
    [Range(1, 730)]
    public int ValidityDays { get; init; }
    [Range(100, 1_000_000)]
    public int PriceCents { get; init; }
}

public sealed class ScheduleRequest
{
    // Ignoré à la création d’une activité (le créneau lui est rattaché).
    public int ActivityId { get; init; }
    [Range(0, 6)]
    public DayOfWeek DayOfWeek { get; init; }
    // Heure locale (Bruxelles) au format HH:mm.
    [Required, RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$")]
    public string StartTime { get; init; } = "";
    [Range(15, 240)]
    public int DurationMinutes { get; init; } = 45;
    [Range(1, 100)]
    public int Capacity { get; init; } = 16;
    [StringLength(80)]
    public string? CoachName { get; init; }
}

/// <summary>Effet d’un changement d’horaire sur les séances déjà planifiées.</summary>
public sealed record ScheduleChangeDto(
    ScheduleAdminDto? Schedule, int SessionsCreated, int SessionsRemoved, int SessionsKeptWithBookings, string Message);

public sealed record PlanRemovalDto(int PlanId, string Outcome, string Message);

public sealed class AdjustCreditsRequest
{
    [Range(-100, 100)]
    public int Delta { get; init; }
    [Required]
    public string Reason { get; init; } = "";
    [StringLength(500)]
    public string? Comment { get; init; }
}

public sealed record SubscriptionRowDto(
    int Id,
    string UserId,
    string ClientName,
    string ClientEmail,
    int ActivityId,
    string ActivityName,
    string PlanName,
    int CreditsRemaining,
    int CreditsTotal,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset ExpiresAtUtc,
    string State,
    bool Renewed,
    int? PaidAmountCents,
    string? PaymentMethod,
    int AdjustmentCount);

public sealed record SubscriptionCountsDto(int Active, int Expiring, int LastCredit, int Exhausted, int Expired, int All);

public sealed record SubscriptionBoardDto(SubscriptionCountsDto Counts, IReadOnlyList<SubscriptionRowDto> Items);

public sealed record AdjustmentDto(
    int Id,
    int SubscriptionId,
    string UserId,
    string ClientName,
    string ActivityName,
    string PlanName,
    string Kind,
    int CreditsDelta,
    int DaysDelta,
    int CreditsBefore,
    int CreditsAfter,
    DateTimeOffset ExpiresBeforeUtc,
    DateTimeOffset ExpiresAfterUtc,
    string Reason,
    string? Comment,
    string? PerformedByName,
    DateTimeOffset CreatedAtUtc);
