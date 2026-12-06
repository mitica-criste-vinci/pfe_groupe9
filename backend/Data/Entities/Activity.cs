namespace Kineline.Api.Data.Entities;

public sealed class Activity
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
    public ICollection<ActivitySchedule> Schedules { get; set; } = new List<ActivitySchedule>();
    public ICollection<SubscriptionPlan> SubscriptionPlans { get; set; } = new List<SubscriptionPlan>();
}