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
    /// <summary>Mise en vente à partir de cette date (ex. nouveau tarif). Null : en vente tout de suite.</summary>
    public DateOnly? AvailableFrom { get; set; }
    public Activity Activity { get; set; } = null!;
    public Activity? SecondaryActivity { get; set; }
    public ICollection<ClientSubscription> ClientSubscriptions { get; set; } = new List<ClientSubscription>();
}
