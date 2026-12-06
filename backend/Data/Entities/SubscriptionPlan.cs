namespace Kineline.Api.Data.Entities;

public sealed class SubscriptionPlan
{
    public int Id { get; set; }
    public int ActivityId { get; set; }
    public required string Name { get; set; }
    public int CreditsGranted { get; set; }
    public int ValidityDays { get; set; }
    public int PriceCents { get; set; }
    public bool IsActive { get; set; } = true;
    public Activity Activity { get; set; } = null!;
    public ICollection<ClientSubscription> ClientSubscriptions { get; set; } = new List<ClientSubscription>();
}
