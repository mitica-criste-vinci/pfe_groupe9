namespace Kineline.Api.Data.Entities;

public sealed class Activity
{
    public int Id { get; set; }
    public required string Name { get; set; }
    /// <summary>Adresse de la page de l'activité (/activites/{Slug}), générée à partir du nom à la création.</summary>
    public string Slug { get; set; } = "";
    /// <summary>Phrase d'accroche affichée sur l'accueil et la page des abonnements.</summary>
    public string Summary { get; set; } = "";
    /// <summary>Présentation détaillée affichée sur la page de l'activité.</summary>
    public string Description { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
    public ICollection<ActivitySchedule> Schedules { get; set; } = new List<ActivitySchedule>();
    public ICollection<SubscriptionPlan> SubscriptionPlans { get; set; } = new List<SubscriptionPlan>();
}
