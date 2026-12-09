namespace Kineline.Api.Data.Entities;

public sealed class SubscriptionPlan
{
    public int Id { get; set; }
    public int ActivityId { get; set; }
    // Formule combinée (ex. 5 Aquabike + 5 Aquapower) : les séances sont partagées moitié-moitié
    // entre ActivityId et SecondaryActivityId.
    public int? SecondaryActivityId { get; set; }
    public required string Name { get; set; }
    public int CreditsGranted { get; set; }
    public int ValidityDays { get; set; }
    public int PriceCents { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>
    /// Formule simple : en vente seulement à partir de cette date (ex. nouveau tarif).
    /// Combiné : date de sortie ; avant, il est annoncé et en prévente (l’abonnement commence ce jour-là).
    /// Null : tout de suite.
    /// </summary>
    public DateOnly? AvailableFrom { get; set; }
    /// <summary>Création par un gestionnaire (null pour le catalogue de départ) : sert à annoncer les nouveautés.</summary>
    public DateTimeOffset? CreatedAtUtc { get; set; }
    public Activity Activity { get; set; } = null!;
    public Activity? SecondaryActivity { get; set; }
    public ICollection<ClientSubscription> ClientSubscriptions { get; set; } = new List<ClientSubscription>();
}
