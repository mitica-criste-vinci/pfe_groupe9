namespace Kineline.Api.Configuration;

public sealed class PaymentOptions
{
    public const string SectionName = "Payments";

    /// <summary>« Fake » pour la démonstration. Un prestataire réel (Stripe) s’ajoute via IPaymentProvider.</summary>
    public string Provider { get; set; } = "Fake";

    /// <summary>Adresse publique du frontend, utilisée dans les liens et QR codes de paiement.</summary>
    public string PublicAppUrl { get; set; } = "http://localhost:4200";

    /// <summary>Durée de validité d’une page de paiement en ligne avant expiration.</summary>
    public int CheckoutLifetimeMinutes { get; set; } = 30;
}
