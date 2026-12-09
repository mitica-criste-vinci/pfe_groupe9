using Kineline.Api.Data;

namespace Kineline.Api.Data.Entities;

public sealed class ClientSubscription
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int SubscriptionPlanId { get; set; }
    public DateTimeOffset PurchasedAtUtc { get; set; }
    public DateTimeOffset StartsAtUtc { get; set; }
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public int CreditsRemaining { get; set; }
    public required string Status { get; set; }
    /// <summary>
    /// Abonnement acheté par anticipation : celui qu’il prolonge. Ses dates sont alors calculées
    /// à partir des réservations du précédent (voir SubscriptionChain).
    /// </summary>
    public int? PreviousSubscriptionId { get; set; }
    public ClientSubscription? PreviousSubscription { get; set; }
    public ApplicationUser User { get; set; } = null!;
    public SubscriptionPlan SubscriptionPlan { get; set; } = null!;
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<SubscriptionAdjustment> Adjustments { get; set; } = new List<SubscriptionAdjustment>();
}
