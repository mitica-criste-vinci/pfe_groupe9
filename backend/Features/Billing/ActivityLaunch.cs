using Kineline.Api.Data.Entities;

namespace Kineline.Api.Services;

/// <summary>
/// Date de lancement d’une activité et date de mise en vente d’une formule.
///
/// Une activité dont la date de lancement est à venir est annoncée aux clients : on peut déjà
/// acheter ses formules (prévente), mais l’abonnement ne commence qu’au lancement, et ses séances
/// ne sont planifiées qu’à partir de cette date. Une formule n’est vendue qu’à partir de sa date
/// de mise en vente (ex. nouveau tarif au 1er février).
/// </summary>
public static class ActivityLaunch
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    public static DateOnly Today(DateTimeOffset now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Brussels).DateTime);

    /// <summary>Minuit (heure de Bruxelles) du jour donné, en UTC.</summary>
    public static DateTimeOffset StartUtc(DateOnly date) =>
        new(TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified), Brussels));

    /// <summary>Lancement encore à venir : la plus tardive des dates des activités données, sinon null.</summary>
    public static DateOnly? Pending(DateOnly today, params DateOnly?[] startsOn)
    {
        var latest = startsOn.OfType<DateOnly>().DefaultIfEmpty().Max();
        return latest > today ? latest : null;
    }

    /// <summary>Lancement à venir des activités d’une formule (Activity et SecondaryActivity chargées).</summary>
    public static DateOnly? Pending(SubscriptionPlan plan, DateOnly today) =>
        Pending(today, plan.Activity.StartsOn, plan.SecondaryActivity?.StartsOn);

    public static bool IsOnSale(SubscriptionPlan plan, DateOnly today) =>
        plan.AvailableFrom is null || plan.AvailableFrom <= today;
}
