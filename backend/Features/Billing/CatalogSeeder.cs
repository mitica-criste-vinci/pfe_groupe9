using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

/// <summary>
/// Données de départ du centre (présentation Kineline, tarifs au 01/01/2027).
/// Chaque bloc n’est inséré que si la table correspondante est vide : rien n’est écrasé.
/// Les activités ajoutées ensuite par le gestionnaire viennent de la base : le frontend les charge au démarrage.
/// </summary>
public static class CatalogSeeder
{
    private const int Aquabike = 1, Aquagym = 2, Aquapower = 3;

    public static async Task EnsureCatalogAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        if (!await db.Activities.AnyAsync())
        {
            db.Activities.AddRange(
                new Activity
                {
                    Id = Aquabike, Name = "Aquabike", Slug = "aquabike",
                    Summary = "Du vélo dans l’eau pour travailler l’endurance.",
                    Description = "En selle sur un vélo immergé, vous faites tourner les jambes contre la résistance de l’eau. La cadence du pédalage donne son rythme à la séance."
                },
                new Activity
                {
                    Id = Aquagym, Name = "Aquagym", Slug = "aquagym",
                    Summary = "De la gymnastique dans l’eau pour mobiliser tout le corps.",
                    Description = "Debout dans le bassin, vous alternez mouvements des bras, pas et levées de jambes. L’eau accompagne les déplacements pendant les exercices de coordination."
                },
                new Activity
                {
                    Id = Aquapower, Name = "Aquapower", Slug = "aquapower",
                    Summary = "Des mouvements dynamiques contre la résistance de l’eau.",
                    Description = "Vous poussez et ramenez l’eau avec les bras et les jambes. L’amplitude et la vitesse des mouvements font varier l’effort au fil des exercices."
                });
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync(
                "SELECT setval(pg_get_serial_sequence('\"Activity\"', 'Id'), (SELECT MAX(\"Id\") FROM \"Activity\"))");
        }

        if (!await db.ActivitySchedules.AnyAsync())
        {
            db.ActivitySchedules.AddRange(
                Slots(Aquabike, DayOfWeek.Monday, "18:30", "19:30", "20:15")
                .Concat(Slots(Aquabike, DayOfWeek.Wednesday, "17:45", "18:30", "19:30", "20:15"))
                .Concat(Slots(Aquabike, DayOfWeek.Friday, "12:30"))
                .Concat(Slots(Aquabike, DayOfWeek.Saturday, "09:00", "09:45", "10:30"))
                .Concat(Slots(Aquagym, DayOfWeek.Monday, "13:00", "13:45"))
                .Concat(Slots(Aquagym, DayOfWeek.Tuesday, "09:45", "10:30"))
                .Concat(Slots(Aquagym, DayOfWeek.Thursday, "10:00", "10:45"))
                .Concat(Slots(Aquapower, DayOfWeek.Tuesday, "18:30", "19:15"))
                .Concat(Slots(Aquapower, DayOfWeek.Thursday, "18:30", "19:15")));
            await db.SaveChangesAsync();
        }

        if (!await db.SubscriptionPlans.AnyAsync())
        {
            db.SubscriptionPlans.AddRange(
                Plan(Aquabike, "10 séances · 6 semaines", 10, 42, 11000),
                Plan(Aquabike, "10 séances · 15 semaines", 10, 105, 14000),
                Plan(Aquabike, "20 séances · 25 semaines", 20, 175, 26000),
                Plan(Aquabike, "40 séances · 1 an", 40, 365, 44000),
                Plan(Aquagym, "10 séances · 15 semaines", 10, 105, 10500),
                Plan(Aquagym, "20 séances · 25 semaines", 20, 175, 20000),
                Plan(Aquagym, "40 séances · 1 an", 40, 365, 38000),
                Plan(Aquapower, "10 séances · 6 semaines", 10, 42, 10500),
                Plan(Aquapower, "10 séances · 15 semaines", 10, 105, 12000),
                Plan(Aquapower, "20 séances · 25 semaines", 20, 175, 23000),
                Plan(Aquapower, "40 séances · 1 an", 40, 365, 43000));
            await db.SaveChangesAsync();
        }

        // Formules combinées Aquabike + Aquapower (séances partagées moitié-moitié).
        if (!await db.SubscriptionPlans.AnyAsync(plan => plan.SecondaryActivityId != null))
        {
            db.SubscriptionPlans.AddRange(
                Combo("Combiné 5 + 5 · 15 semaines", 10, 105, 13000),
                Combo("Combiné 5 + 5 · 6 semaines", 10, 42, 10750),
                Combo("Combiné 10 + 10 · 25 semaines", 20, 175, 24500));
            await db.SaveChangesAsync();
        }

        await RetireSingleSessionPlansAsync(db);
    }

    /// <summary>
    /// Plus d’abonnement à une seule séance : une séance isolée se réserve puis se paie à l’unité.
    /// Les anciennes formules à 1 séance jamais vendues sont supprimées ; celles déjà vendues
    /// sont retirées de la vente pour garder l’historique des clients.
    /// </summary>
    private static async Task RetireSingleSessionPlansAsync(ApplicationDbContext db)
    {
        var singles = await db.SubscriptionPlans.Where(plan => plan.CreditsGranted < 2).ToListAsync();
        if (singles.Count == 0) return;

        foreach (var plan in singles)
        {
            var used = await db.ClientSubscriptions.AnyAsync(cs => cs.SubscriptionPlanId == plan.Id)
                       || await db.Payments.AnyAsync(payment => payment.SubscriptionPlanId == plan.Id);
            if (used) plan.IsActive = false;
            else db.SubscriptionPlans.Remove(plan);
        }
        await db.SaveChangesAsync();
    }

    private static SubscriptionPlan Combo(string name, int credits, int validityDays, int priceCents)
    {
        var plan = Plan(Aquabike, name, credits, validityDays, priceCents);
        plan.SecondaryActivityId = Aquapower;
        return plan;
    }

    private static IEnumerable<ActivitySchedule> Slots(int activityId, DayOfWeek day, params string[] times) =>
        times.Select(time => new ActivitySchedule
        {
            ActivityId = activityId,
            DayOfWeek = day,
            LocalStartTime = TimeOnly.Parse(time),
            DurationMinutes = 45,
            Capacity = 16
        });

    private static SubscriptionPlan Plan(int activityId, string name, int credits, int validityDays, int priceCents) => new()
    {
        ActivityId = activityId,
        Name = name,
        CreditsGranted = credits,
        ValidityDays = validityDays,
        PriceCents = priceCents
    };
}
