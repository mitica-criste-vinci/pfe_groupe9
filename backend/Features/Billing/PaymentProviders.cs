using System.Security.Cryptography;
using Kineline.Api.Data.Entities;
using Microsoft.Extensions.Options;

namespace Kineline.Api.Billing;

public sealed record ProviderCheckout(string SessionId, string Url);

/// <summary>
/// Prestataire de paiement en ligne. L’application ne dépend que de cette interface :
/// passer de la démonstration à Stripe revient à écrire une implémentation de plus
/// (Checkout Session + webhook qui appelle <see cref="IBillingService.CompleteCheckout"/>).
/// </summary>
public interface IPaymentProvider
{
    string Name { get; }
    ProviderCheckout CreateCheckout(Payment payment, SubscriptionPlan plan);
}

/// <summary>
/// Prestataire simulé : la page de paiement est servie par le frontend (/paiement/{sessionId})
/// et confirme le paiement comme le ferait le webhook d’un vrai prestataire.
/// </summary>
public sealed class FakePaymentProvider(IOptions<PaymentOptions> options) : IPaymentProvider
{
    public string Name => "Fake";

    public ProviderCheckout CreateCheckout(Payment payment, SubscriptionPlan plan)
    {
        // Identifiant non devinable : il sert de « clé » à la page de paiement publique.
        var sessionId = "fake_cs_" + RandomNumberGenerator.GetHexString(40, lowercase: true);
        var baseUrl = options.Value.PublicAppUrl.TrimEnd('/');
        return new ProviderCheckout(sessionId, $"{baseUrl}/paiement/{sessionId}");
    }
}
