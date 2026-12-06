using Kineline.Api.Data;

namespace Kineline.Api.Data.Entities;

/// <summary>
/// Journal des modifications d’un abonnement (crédits ajoutés/retirés, prolongation).
/// Chaque ligne garde l’état avant/après, le motif et l’auteur : rien n’est modifié sans trace.
/// </summary>
public sealed class SubscriptionAdjustment
{
    public int Id { get; set; }
    public int ClientSubscriptionId { get; set; }
    public required string Kind { get; set; }
    public int CreditsDelta { get; set; }
    public int DaysDelta { get; set; }
    public int CreditsBefore { get; set; }
    public int CreditsAfter { get; set; }
    public DateTimeOffset ExpiresBeforeUtc { get; set; }
    public DateTimeOffset ExpiresAfterUtc { get; set; }
    public required string Reason { get; set; }
    public string? Comment { get; set; }
    public string? PerformedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public ClientSubscription ClientSubscription { get; set; } = null!;
    public ApplicationUser? PerformedByUser { get; set; }
}
