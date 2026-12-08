using Kineline.Api.Data;

namespace Kineline.Api.Data.Entities;

public sealed class Payment
{
    public int Id { get; set; }
    public int? ReservationId { get; set; }
    public int? ClientSubscriptionId { get; set; }

    /// <summary>Client concerné par le paiement (celui qui reçoit l’abonnement).</summary>
    public string? UserId { get; set; }

    /// <summary>Formule achetée. L’abonnement n’est créé qu’une fois le paiement réglé.</summary>
    public int? SubscriptionPlanId { get; set; }

    public int AmountCents { get; set; }
    public required string Method { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? PaidAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }

    /// <summary>Identifiant de la session chez le prestataire de paiement (Fake ou Stripe).</summary>
    public string? ProviderSessionId { get; set; }
    public string? FailureReason { get; set; }

    /// <summary>Membre du personnel qui a encaissé ou lancé le paiement à l’accueil.</summary>
    public string? RecordedByUserId { get; set; }

    public Reservation? Reservation { get; set; }
    public ClientSubscription? ClientSubscription { get; set; }
    public SubscriptionPlan? SubscriptionPlan { get; set; }
    public ApplicationUser? User { get; set; }
    public ApplicationUser? RecordedByUser { get; set; }
}
