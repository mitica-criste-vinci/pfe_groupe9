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
    /// <summary>
    /// Lancement de l’activité (heure de Bruxelles) : avant cette date, elle est annoncée aux clients,
    /// ses formules sont en prévente et aucune séance n’est planifiée. Null : disponible tout de suite.
    /// </summary>
    public DateOnly? StartsOn { get; set; }
    /// <summary>
    /// Page de présentation composée par le gestionnaire (JSON, voir PresentationDto).
    /// Null : la page par défaut (texte fourni par Kineline, ou accroche et description).
    /// </summary>
    public string? PresentationJson { get; set; }
    /// <summary>
    /// Brouillon en cours (même format) : visible seulement par le gestionnaire, en aperçu.
    /// Les clients gardent la page publiée (PresentationJson) jusqu’à la publication.
    /// </summary>
    public string? PresentationDraftJson { get; set; }
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
    public ICollection<ActivitySchedule> Schedules { get; set; } = new List<ActivitySchedule>();
    public ICollection<SubscriptionPlan> SubscriptionPlans { get; set; } = new List<SubscriptionPlan>();
}
