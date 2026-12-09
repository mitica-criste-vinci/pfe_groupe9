using Kineline.Api.Data.Entities;

namespace Kineline.Api.Services;

public sealed record ProviderCheckout(string SessionId, string Url);

/// <summary>
/// Prestataire de paiement en ligne. L’application ne dépend que de cette interface :
/// passer de la démonstration à Stripe revient à écrire une implémentation de plus
/// (Checkout Session + webhook qui appelle <see cref="IBillingService.CompleteCheckout"/>).
/// </summary>
public interface IPaymentProvider
{
    string Name { get; }
    /// <summary>Page de paiement pour un abonnement (SubscriptionPlanId) ou des invités (ReservationId).</summary>
    ProviderCheckout CreateCheckout(Payment payment);
}
