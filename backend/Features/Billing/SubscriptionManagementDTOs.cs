using System.ComponentModel.DataAnnotations;

namespace Kineline.Api.Data.DTOs;

public sealed record PlanAdminDto(
    int Id, int ActivityId, string Name, int CreditsGranted, int ValidityDays, int PriceCents,
    bool IsActive, int SoldCount, int ActiveCount,
    // Formule combinée : seconde activité (les séances sont partagées moitié-moitié).
    int? SecondaryActivityId = null);

public sealed record ActivityAdminDto(int Id, string Name, bool IsActive, IReadOnlyList<PlanAdminDto> Plans);

public sealed class ActivityRequest
{
    [Required, StringLength(60, MinimumLength = 2)]
    public string Name { get; init; } = "";
    public bool IsActive { get; init; } = true;
}

public sealed class PlanRequest
{
    public int ActivityId { get; init; }
    // Renseignée pour une formule combinée.
    public int? SecondaryActivityId { get; init; }
    [Required, StringLength(80, MinimumLength = 2)]
    public string Name { get; init; } = "";
    [Range(1, 200)]
    public int CreditsGranted { get; init; }
    [Range(1, 730)]
    public int ValidityDays { get; init; }
    [Range(100, 1_000_000)]
    public int PriceCents { get; init; }
    public bool IsActive { get; init; } = true;
}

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
