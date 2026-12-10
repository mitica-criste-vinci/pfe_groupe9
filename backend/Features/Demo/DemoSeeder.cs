using System.Text;
using Kineline.Api.Auth;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.SubscriptionExtensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

/// <summary>
/// Remplit la base avec des données fictives pour la démo client (voir SCENARIO_DEMO.md).
/// Lancement : <c>dotnet run -- --seed-demo</c>. Toutes les dates sont calculées à partir
/// d’aujourd’hui : le scénario reste valable quel que soit le jour de la démo.
/// Relancer la commande supprime d’abord les données de démo précédentes (comptes en
/// @demo.kineline.be) puis les recrée ; les autres données ne sont pas touchées.
/// </summary>
public static class DemoSeeder
{
    public const string Password = "KinelineDemo2027";
    private const string Domain = "@demo.kineline.be";
    // Marque invisible (espace insécable final) des séances annulées par le scénario : remises en place au prochain lancement.
    private const string DemoTag = "\u00A0";
    private const int Aquabike = 1, Aquagym = 2, Aquapower = 3;
    private const int SingleSessionPriceCents = 1700;

    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    public static async Task RunAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();

        Console.WriteLine("Suppression des anciennes données de démo…");
        await ResetAsync(db, userManager, ct);

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Brussels).DateTime);
        Console.WriteLine("Suppression du Pilates Reformer (à créer pendant la démo), des formules combinées créées à la main, et formule combinée Aquabike + Aquapower…");
        await RemovePilatesAsync(db, ct);
        await RemoveCreatedCombosAsync(db, ct);
        await EnsureDemoActivitiesAsync(db, ct);
        Console.WriteLine("Génération des séances (150 jours passés, 8 semaines à venir)…");
        await provider.GetRequiredService<ISessionsService>()
            .GenerateSessions(today.AddDays(-150), today.AddDays(57), ct);

        var builder = new Builder(db, userManager, today);
        await builder.LoadAsync(ct);
        await builder.BuildScenarioAsync(ct);

        Console.WriteLine();
        Console.WriteLine("Données de démo créées. Mot de passe de tous les comptes : " + Password);
        foreach (var (email, role) in builder.Accounts)
            Console.WriteLine($"  {role,-13} {email}");
    }

    // ───────────────────────────── Activités de la démo ─────────────────────────────

    public const string PilatesSlug = "pilates-reformer";

    /// <summary>
    /// Page de présentation toute prête pour le Pilates Reformer : quand le gestionnaire crée l’activité
    /// pendant la démo, elle arrive en brouillon (voir SubscriptionManagementService.CreateActivity),
    /// pour ne pas devoir la rédiger en direct. Il ne reste qu’à la relire, la voir en aperçu et la publier.
    /// </summary>
    public static PresentationDto PilatesPresentationDraft() => new()
    {
        Title = "Découvrir le Pilates Reformer",
        Tagline = ["Renforcez votre corps en douceur, sur machine.", "Huit personnes au maximum par cours."],
        Left =
        [
            new() { Kind = "eyebrow", Text = "Nouveau chez Kineline" },
            new() { Kind = "h2", Text = "Le Pilates, version machine" },
            new() { Kind = "lead", Text = "Le Reformer guide chaque mouvement grâce à ses ressorts." },
            new() { Kind = "p", Text = "On travaille la posture, le gainage et la souplesse sans à-coups. La résistance s’adapte à chacun : le cours convient aussi bien pour reprendre une activité en douceur que pour aller plus loin." },
            new() { Kind = "quote", Text = "Un cours exigeant mais accessible, encadré par un kinésithérapeute." }
        ],
        Right =
        [
            new() { Kind = "eyebrow", Text = "La séance • 50 min" },
            new() { Kind = "list", Style = "pills", Items = ["Échauffement", "Gainage", "Renforcement", "Étirements"] },
            new() { Kind = "divider" },
            new() { Kind = "eyebrow", Text = "Bon à savoir" },
            new()
            {
                Kind = "list", Style = "bullets",
                Items = ["Petit groupe : 8 machines", "Tenue souple et chaussettes antidérapantes", "Aucun prérequis"]
            }
        ]
    };
    public const string ComboPlanName = "Combiné 5 + 5 · 15 semaines";
    /// <summary>Motif à saisir pour la fermeture créée en direct : la remise à zéro de la démo la retire.</summary>
    public const string DemoClosureReason = "Entretien du bassin";

    /// <summary>
    /// Formule combinée Aquabike + Aquapower (5 + 5) du catalogue, utilisée par Jean.
    /// L’ancienne formule de démo Aquagym + Aquapower (même nom) est retirée du catalogue.
    /// </summary>
    private static async Task EnsureDemoActivitiesAsync(ApplicationDbContext db, CancellationToken ct)
    {
        if (!await db.SubscriptionPlans.AnyAsync(plan => plan.ActivityId == Aquabike
                && plan.SecondaryActivityId == Aquapower && plan.Name == ComboPlanName, ct))
            db.SubscriptionPlans.Add(new SubscriptionPlan
            {
                ActivityId = Aquabike, SecondaryActivityId = Aquapower, Name = ComboPlanName,
                CreditsGranted = 10, ValidityDays = 105, PriceCents = 13000, IsActive = true
            });

        var legacy = await db.SubscriptionPlans
            .Where(plan => plan.ActivityId == Aquagym && plan.SecondaryActivityId == Aquapower && plan.Name == ComboPlanName)
            .ToListAsync(ct);
        foreach (var plan in legacy)
        {
            var used = await db.ClientSubscriptions.AnyAsync(item => item.SubscriptionPlanId == plan.Id, ct)
                       || await db.Payments.AnyAsync(item => item.SubscriptionPlanId == plan.Id, ct);
            if (used) plan.IsActive = false;
            else db.SubscriptionPlans.Remove(plan);
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Pilates Reformer : le gestionnaire la crée lui-même pendant la démo. La remise à zéro la supprime
    /// entièrement (formules, horaires, séances et tout ce qui en dépend) pour pouvoir rejouer sa création.
    /// </summary>
    private static async Task RemovePilatesAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var activityIds = await db.Activities.Where(activity => activity.Slug == PilatesSlug)
            .Select(activity => activity.Id).ToListAsync(ct);
        if (activityIds.Count == 0) return;

        var planIds = db.SubscriptionPlans
            .Where(plan => activityIds.Contains(plan.ActivityId)
                || (plan.SecondaryActivityId != null && activityIds.Contains(plan.SecondaryActivityId.Value)))
            .Select(plan => plan.Id);
        var subscriptionIds = db.ClientSubscriptions.Where(item => planIds.Contains(item.SubscriptionPlanId))
            .Select(item => item.Id);
        var sessionIds = db.Sessions.Where(item => activityIds.Contains(item.ActivityId)).Select(item => item.Id);
        var reservationIds = db.Reservations
            .Where(item => sessionIds.Contains(item.SessionId)
                || (item.ClientSubscriptionId != null && subscriptionIds.Contains(item.ClientSubscriptionId.Value)))
            .Select(item => item.Id);

        await db.Payments.Where(item =>
                (item.ReservationId != null && reservationIds.Contains(item.ReservationId.Value))
                || (item.ClientSubscriptionId != null && subscriptionIds.Contains(item.ClientSubscriptionId.Value))
                || (item.SubscriptionPlanId != null && planIds.Contains(item.SubscriptionPlanId.Value)))
            .ExecuteDeleteAsync(ct);
        await db.Reservations.Where(item => reservationIds.Contains(item.Id)).ExecuteDeleteAsync(ct);
        await db.WaitlistEntries.Where(item => sessionIds.Contains(item.SessionId)).ExecuteDeleteAsync(ct);
        await db.SubscriptionAdjustments.Where(item => subscriptionIds.Contains(item.ClientSubscriptionId)).ExecuteDeleteAsync(ct);
        await db.SubscriptionExtensionRequests.Where(item => subscriptionIds.Contains(item.ClientSubscriptionId)).ExecuteDeleteAsync(ct);
        await db.ClientSubscriptions.Where(item => item.PreviousSubscriptionId != null && subscriptionIds.Contains(item.PreviousSubscriptionId.Value))
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.PreviousSubscriptionId, (int?)null), ct);
        await db.ClientSubscriptions.Where(item => subscriptionIds.Contains(item.Id)).ExecuteDeleteAsync(ct);
        await db.Sessions.Where(item => activityIds.Contains(item.ActivityId)).ExecuteDeleteAsync(ct);
        await db.SubscriptionPlans.Where(plan => activityIds.Contains(plan.ActivityId)
                || (plan.SecondaryActivityId != null && activityIds.Contains(plan.SecondaryActivityId.Value)))
            .ExecuteDeleteAsync(ct);
        await db.ActivitySchedules.Where(item => activityIds.Contains(item.ActivityId)).ExecuteDeleteAsync(ct);
        await db.Activities.Where(activity => activityIds.Contains(activity.Id)).ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Formules combinées créées par un gestionnaire (pendant une démo ou une répétition) : la remise à zéro
    /// les supprime, pour revenir au catalogue de départ et ne pas les annoncer comme nouveautés aux clients.
    /// Une formule encore achetée par un client qui n’est pas de démo est seulement désactivée.
    /// </summary>
    private static async Task RemoveCreatedCombosAsync(ApplicationDbContext db, CancellationToken ct)
    {
        var combos = await db.SubscriptionPlans
            .Where(plan => plan.SecondaryActivityId != null && plan.CreatedAtUtc != null)
            .ToListAsync(ct);
        foreach (var plan in combos)
        {
            var used = await db.ClientSubscriptions.AnyAsync(item => item.SubscriptionPlanId == plan.Id, ct)
                       || await db.Payments.AnyAsync(item => item.SubscriptionPlanId == plan.Id, ct);
            if (used) plan.IsActive = false;
            else db.SubscriptionPlans.Remove(plan);
        }
        await db.SaveChangesAsync(ct);
    }

    // ───────────────────────────── Nettoyage ─────────────────────────────

    private static async Task ResetAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager, CancellationToken ct)
    {
        var demoUsers = await db.Users.Where(user => user.Email!.EndsWith(Domain)).ToListAsync(ct);
        var ids = demoUsers.Select(user => user.Id).ToList();

        // Séances à venir annulées en direct pendant une démo (par le gestionnaire de démo) :
        // elles redeviennent normales, pour pouvoir rejouer le scénario.
        var cancelledLive = db.Reservations
            .Where(item => item.CancelledByUserId != null && ids.Contains(item.CancelledByUserId)
                && item.Session.Status == SessionStatus.Cancelled
                && item.Session.StartsAtUtc > DateTimeOffset.UtcNow)
            .Select(item => item.SessionId);
        await db.Sessions.Where(item => cancelledLive.Contains(item.Id))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.Status, SessionStatus.Scheduled)
                .SetProperty(item => item.CancellationReason, (string?)null), ct);

        // Fermeture créée en direct pendant la démo (motif imposé par SCENARIO_DEMO.md) : retirée, ses séances rouvertes.
        await db.Sessions.Where(item => item.CancellationReason == "Fermeture du centre : " + DemoClosureReason
                && item.StartsAtUtc > DateTimeOffset.UtcNow)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.Status, SessionStatus.Scheduled)
                .SetProperty(item => item.CancellationReason, (string?)null), ct);
        await db.ClosurePeriods.Where(item => item.Reason == DemoClosureReason).ExecuteDeleteAsync(ct);

        await db.Notifications.Where(item => ids.Contains(item.UserId)).ExecuteDeleteAsync(ct);
        await db.SubscriptionAdjustments.Where(item => ids.Contains(item.ClientSubscription.UserId)).ExecuteDeleteAsync(ct);
        await db.SubscriptionExtensionRequests.Where(item => ids.Contains(item.ClientSubscription.UserId)).ExecuteDeleteAsync(ct);
        await db.Payments.Where(item =>
                (item.UserId != null && ids.Contains(item.UserId))
                || (item.Reservation != null && item.Reservation.UserId != null && ids.Contains(item.Reservation.UserId))
                || (item.Reservation != null && item.Reservation.GuestEmail != null && item.Reservation.GuestEmail.EndsWith(Domain))
                || (item.ClientSubscription != null && ids.Contains(item.ClientSubscription.UserId)))
            .ExecuteDeleteAsync(ct);
        await db.WaitlistEntries.Where(item => ids.Contains(item.UserId)).ExecuteDeleteAsync(ct);
        await db.Reservations.Where(item =>
                (item.UserId != null && ids.Contains(item.UserId))
                || (item.GuestEmail != null && item.GuestEmail.EndsWith(Domain)))
            .ExecuteDeleteAsync(ct);
        await db.ClientSubscriptions.Where(item => ids.Contains(item.UserId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.PreviousSubscriptionId, (int?)null), ct);
        await db.ClientSubscriptions.Where(item => ids.Contains(item.UserId)).ExecuteDeleteAsync(ct);

        // Le personnel de démo a pu agir sur d’autres données pendant une démo : on détache ces traces.
        await db.Payments.Where(item => item.RecordedByUserId != null && ids.Contains(item.RecordedByUserId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RecordedByUserId, (string?)null), ct);
        await db.Reservations.Where(item => item.CancelledByUserId != null && ids.Contains(item.CancelledByUserId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.CancelledByUserId, (string?)null), ct);
        await db.Reservations.Where(item => item.AttendanceMarkedByUserId != null && ids.Contains(item.AttendanceMarkedByUserId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.AttendanceMarkedByUserId, (string?)null), ct);
        await db.SubscriptionAdjustments.Where(item => item.PerformedByUserId != null && ids.Contains(item.PerformedByUserId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.PerformedByUserId, (string?)null), ct);
        await db.SubscriptionExtensionRequests.Where(item => item.ReviewedByUserId != null && ids.Contains(item.ReviewedByUserId))
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.ReviewedByUserId, (string?)null), ct);

        // Séances annulées par le scénario : elles redeviennent normales.
        await db.Sessions.Where(item => item.CancellationReason != null
                && (item.CancellationReason.EndsWith(DemoTag) || item.CancellationReason.StartsWith("[Démo] ")))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.Status, SessionStatus.Scheduled)
                .SetProperty(item => item.CancellationReason, (string?)null), ct);

        foreach (var user in demoUsers)
        {
            var result = await userManager.DeleteAsync(user);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Impossible de supprimer {user.Email} : "
                    + string.Join(", ", result.Errors.Select(error => error.Description)));
        }
    }

    // ───────────────────────────── Scénario ─────────────────────────────

    private sealed class Builder(ApplicationDbContext db, UserManager<ApplicationUser> userManager, DateOnly today)
    {
        private readonly DateTimeOffset now = DateTimeOffset.UtcNow;
        private readonly Random random = new(2027);
        private readonly Dictionary<int, int> occupancy = new();
        private readonly HashSet<int> reservedSessions = new();
        private readonly HashSet<(string UserId, int SessionId)> booked = new();
        private readonly HashSet<(string UserId, int ActivityId)> chains = new();
        private List<Session> sessions = [];
        private List<SubscriptionPlan> plans = [];
        private ApplicationUser manager = null!;
        private ApplicationUser student = null!;

        public List<(string Email, string Role)> Accounts { get; } = [];

        public async Task LoadAsync(CancellationToken ct)
        {
            plans = await db.SubscriptionPlans.ToListAsync(ct);
            var from = Utc(today.AddDays(-150), "00:00");
            sessions = await db.Sessions
                .Where(session => session.StartsAtUtc >= from && session.CancellationReason == null)
                .OrderBy(session => session.StartsAtUtc)
                .ToListAsync(ct);
            var counts = await db.Reservations
                .Where(reservation => reservation.CancelledAtUtc == null && reservation.Session.StartsAtUtc >= from)
                .GroupBy(reservation => reservation.SessionId)
                .Select(group => new { group.Key, Count = group.Sum(reservation => reservation.PartySize) })
                .ToListAsync(ct);
            foreach (var count in counts) occupancy[count.Key] = count.Count;
        }

        public async Task BuildScenarioAsync(CancellationToken ct)
        {
            manager = await CreateUser("Sophie", "Martin", "gestion", AppRole.Gestionnaire);
            student = await CreateUser("Lucas", "Dubois", "etudiant", AppRole.Etudiant);

            // Sessions réservées par les personnages principaux, pour que les clients « figurants »
            // ne prennent pas les places dont le scénario a besoin.
            // À partir d’après-demain : ces séances restent à venir même si la démo a lieu le lendemain du chargement.
            var fullSession = Series(Aquabike, "10:30", [DayOfWeek.Saturday], today.AddDays(2)).First();
            reservedSessions.Add(fullSession.Id);

            await MarieAsync();
            await JeanAsync();
            await ThomasAsync();
            await NadiaAsync();
            GuestReservation();
            await db.SaveChangesAsync(ct);

            var extras = await ExtrasAsync(fullSession);
            FillUpcomingSessions(extras, []);
            await db.SaveChangesAsync(ct);

            foreach (var (userId, activityId) in chains)
                await SubscriptionChain.Recalculate(db, userId, activityId, ct);
            await db.SaveChangesAsync(ct);
        }

        // 1. Peut acheter par anticipation : 12 jours restants, 2 crédits libres.
        private async Task MarieAsync()
        {
            var marie = await CreateUser("Marie", "Lambert", "marie.lambert", AppRole.Client);
            var subscription = Subscribe(marie, Aquabike, "10 séances · 6 semaines", today.AddDays(-30), PaymentMethods.Online);
            var series = Series(Aquabike, "18:30", [DayOfWeek.Monday, DayOfWeek.Wednesday], today.AddDays(-29));
            foreach (var session in series.Where(IsPast).Take(6)) Book(marie, session, subscription);
            foreach (var session in series.Where(IsFuture).Take(2)) Book(marie, session, subscription);
            Notify(marie, "Bienvenue chez Kineline", "Votre abonnement Aquabike est actif. Bonnes séances !", -30);
        }

        // 2. Jean réunit les cas particuliers des abonnés, pour ne montrer qu’un seul compte :
        //    - un ancien Aquabike terminé (historique pour les statistiques par client) ;
        //    - un combiné Aquabike + Aquapower (5 + 5) actif, avec une absence, une annulation dans les délais
        //      (séance rendue), une annulation tardive (séance comptée) et une séance annulée automatiquement
        //      faute de participants (séance rendue, +7 jours) ;
        //    - un Aquabike anticipé qui suit le combiné. La moitié Aquabike est pleine (3 séances comptées
        //      + 2 réservées) : la 3e réservation Aquabike tombe sur l’anticipé, qui commence à cette séance.
        //      Si Jean annule à temps une des deux premières, la 3e revient sur le combiné et l’anticipé recule.
        //      La moitié Aquapower (5 séances faites) n’empêche rien : elle ne concerne pas l’Aquabike.
        //    Achat anticipé permis : il ne restait que 2 séances pas encore passées sur le combiné.
        private async Task JeanAsync()
        {
            var jean = await CreateUser("Jean", "Peeters", "jean.peeters", AppRole.Client);

            var previous = Subscribe(jean, Aquabike, "10 séances · 6 semaines", today.AddDays(-100), PaymentMethods.Cash);
            var previousSeries = Series(Aquabike, "19:30", [DayOfWeek.Monday, DayOfWeek.Wednesday], today.AddDays(-99))
                .Where(session => session.StartsAtUtc < previous.ExpiresAtUtc)
                .ToList();
            for (var index = 0; index < Math.Min(9, previousSeries.Count); index++)
                Book(jean, previousSeries[index], previous, attendance: index == 4 ? "Absent" : "Present");

            var combo = Subscribe(jean, Aquabike, ComboPlanName, today.AddDays(-45), PaymentMethods.Card);

            // Moitié Aquabike : présent, absent, annulé à temps (rendu), annulé trop tard (compté), puis 3 réservations.
            var bike = Series(Aquabike, "19:30", [DayOfWeek.Monday, DayOfWeek.Wednesday], today.AddDays(-44));
            var bikePast = bike.Where(IsPast).ToList();
            Book(jean, bikePast[0], combo);
            Book(jean, bikePast[2], combo, attendance: "Absent");
            Cancel(Book(jean, bikePast[5], combo), bikePast[5], late: false);
            var lateSession = bikePast[8];
            Cancel(Book(jean, lateSession, combo), lateSession, late: true);
            foreach (var session in bike.Where(IsFuture).Take(3)) Book(jean, session, combo);

            // Moitié Aquapower : 5 séances faites.
            var power = Series(Aquapower, "18:30", [DayOfWeek.Tuesday], today.AddDays(-44));
            foreach (var session in power.Where(IsPast).Take(5)) Book(jean, session, combo);

            // Séance annulée automatiquement faute de participants (il était seul inscrit) :
            // séance rendue et abonnement prolongé d’une semaine, comme pour toute annulation par Kinéline.
            var lonely = Series(Aquapower, "18:30", [DayOfWeek.Thursday], today.AddDays(-14)).FirstOrDefault(IsPast);
            if (lonely is not null)
                KinelineCancel(jean, lonely, combo,
                    $"{LowAttendancePolicy.Reason} (1 inscrit).", cancelledBy: null,
                    cancelledAt: LowAttendancePolicy.CheckTimeFor(lonely.StartsAtUtc));

            var lateDay = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(lateSession.StartsAtUtc, Brussels).DateTime);
            Notify(jean, "Séance décomptée",
                "Votre annulation est arrivée après la date limite : la séance a été décomptée de votre abonnement.",
                lateDay.DayNumber - today.DayNumber, read: true);

            Subscribe(jean, Aquabike, "10 séances · 6 semaines", today.AddDays(-1), PaymentMethods.Card, previous: combo);
            Notify(jean, "Abonnement anticipé",
                "Votre prochain abonnement Aquabike commencera quand les séances Aquabike de votre combiné seront toutes prises.", -1);
        }

        // 4. Client inactif : abonnement expiré avec 3 séances perdues, plus de visite depuis 3 mois.
        private async Task ThomasAsync()
        {
            var thomas = await CreateUser("Thomas", "Leroy", "thomas.leroy", AppRole.Client);
            var subscription = Subscribe(thomas, Aquapower, "10 séances · 6 semaines", today.AddDays(-135), PaymentMethods.QrCode);
            var series = Series(Aquapower, "18:30", [DayOfWeek.Tuesday, DayOfWeek.Thursday], today.AddDays(-134));
            foreach (var session in series.Where(session => session.StartsAtUtc < subscription.ExpiresAtUtc).Take(7))
                Book(thomas, session, subscription);
        }

        // 5. Abonnement annuel prolongé grâce à un certificat médical + une nouvelle demande en attente.
        private async Task NadiaAsync()
        {
            var nadia = await CreateUser("Nadia", "Benali", "nadia.benali", AppRole.Client);
            var subscription = Subscribe(nadia, Aquabike, "40 séances · 1 an", today.AddDays(-120), PaymentMethods.Card);
            var series = Series(Aquabike, "09:00", [DayOfWeek.Saturday], today.AddDays(-119));
            var past = series.Where(IsPast).ToList();
            // Pas de séance pendant l’arrêt maladie (semaines 7 et 8).
            foreach (var session in past.Where((_, index) => index is not (6 or 7)).Take(14))
                Book(nadia, session, subscription);
            foreach (var session in series.Where(IsFuture).Take(2)) Book(nadia, session, subscription);

            var sickFrom = today.AddDays(-75);
            var sickTo = today.AddDays(-61);
            var approved = new SubscriptionExtensionRequest
            {
                ClientSubscription = subscription,
                Category = ExtensionRequestCategories.MedicalCertificate,
                StartsOn = sickFrom,
                EndsOn = sickTo,
                ClientComment = "Entorse à la cheville, certificat du Dr Wauters joint.",
                CertificatePdf = FakePdf("Certificat medical - Nadia Benali"),
                CertificateFileName = "certificat-medical.pdf",
                Status = ExtensionRequestStatuses.Approved,
                CreatedAtUtc = Utc(today.AddDays(-74), "09:12"),
                ReviewedByUserId = manager.Id,
                ReviewedAtUtc = Utc(today.AddDays(-73), "14:30")
            };
            db.SubscriptionExtensionRequests.Add(approved);
            var expiresBefore = subscription.ExpiresAtUtc;
            subscription.ExpiresAtUtc = expiresBefore.AddDays(sickTo.DayNumber - sickFrom.DayNumber);
            Adjust(subscription, AdjustmentKinds.Extension, expiresBefore, AdjustmentReasons.MedicalCertificate,
                "Demande approuvée : certificat médical du " + sickFrom.ToString("dd/MM") + " au " + sickTo.ToString("dd/MM") + ".",
                approved.ReviewedAtUtc!.Value, manager);

            db.SubscriptionExtensionRequests.Add(new SubscriptionExtensionRequest
            {
                ClientSubscription = subscription,
                Category = ExtensionRequestCategories.Other,
                StartsOn = today.AddDays(20),
                EndsOn = today.AddDays(34),
                ClientComment = "Déplacement professionnel à l’étranger pendant deux semaines.",
                Status = ExtensionRequestStatuses.Pending,
                CreatedAtUtc = Utc(today.AddDays(-2), "20:41")
            });
            // Ancienne prolongation : notification déjà lue, pour que seule celle acceptée en direct apparaisse.
            Notify(nadia, "Prolongation acceptée", "Votre abonnement Aquabike a été prolongé de 14 jours.", -73, read: true);
        }

        /// <summary>Séance annulée par Kinéline (gestionnaire ou contrôle automatique) : crédit rendu, +7 jours, notification.</summary>
        private void KinelineCancel(ApplicationUser user, Session session, ClientSubscription subscription,
            string reason, ApplicationUser? cancelledBy, DateTimeOffset cancelledAt)
        {
            reservedSessions.Add(session.Id);
            var reservation = Book(user, session, subscription, attendance: null);
            session.Status = SessionStatus.Cancelled;
            session.CancellationReason = reason + DemoTag;
            reservation.Status = ReservationStatuses.Cancelled;
            reservation.CancelledAtUtc = cancelledAt;
            reservation.CancelledByUserId = cancelledBy?.Id;
            Release(session);

            var expiresBefore = subscription.ExpiresAtUtc;
            subscription.ExpiresAtUtc = expiresBefore.AddDays(7);
            var date = CancellationPolicy.FormatLocal(session.StartsAtUtc);
            Adjust(subscription, AdjustmentKinds.Extension, expiresBefore, AdjustmentReasons.KinelineCancellation,
                $"Séance du {date} annulée par Kinéline : {reason}", cancelledAt, cancelledBy);
            var activityName = session.ActivityId switch { Aquabike => "Aquabike", Aquagym => "Aquagym", _ => "Aquapower" };
            db.Notifications.Add(new Notification
            {
                UserId = user.Id,
                Title = "Séance annulée",
                Message = $"La séance de {activityName} du {date} est annulée. Motif : {reason}"
                          + (reason.EndsWith('.') ? "" : ".")
                          + " La séance vous est rendue et votre abonnement est prolongé d’une semaine "
                          + $"(jusqu’au {CancellationPolicy.LocalDate(subscription.ExpiresAtUtc).ToString("dd'/'MM'/'yyyy")}).",
                CreatedAtUtc = cancelledAt,
                ReadAtUtc = cancelledAt.AddHours(2)
            });
        }

        // 8. Réservation d’un invité sans compte, pour deux personnes, à payer sur place.
        private void GuestReservation()
        {
            var session = Series(Aquabike, "09:45", [DayOfWeek.Saturday], today.AddDays(2)).First();
            var reservation = new Reservation
            {
                Session = session,
                SessionId = session.Id,
                GuestFirstName = "Paul",
                GuestLastName = "Renard",
                GuestEmail = "paul.renard" + Domain,
                PartySize = 2,
                ReservedAtUtc = now.AddHours(-20),
                Status = ReservationStatuses.Confirmed
            };
            db.Reservations.Add(reservation);
            Take(session, 2);
            db.Payments.Add(new Payment
            {
                Reservation = reservation,
                AmountCents = SingleSessionPriceCents * 2,
                Method = PaymentMethods.Cash,
                Status = PaymentStatuses.Pending,
                CreatedAtUtc = reservation.ReservedAtUtc
            });
        }

        // Clients « figurants » : de l’activité dans le planning, la caisse et les présences.
        private async Task<List<ApplicationUser>> ExtrasAsync(Session fullSession)
        {
            string[] firstNames = ["Julie", "Antoine", "Sarah", "Nicolas", "Laura", "Maxime", "Camille", "Hugo",
                "Léa", "Mehdi", "Charlotte", "Olivier", "Inès", "Bastien", "Elise", "Youssef", "Manon", "Arnaud",
                "Chloé", "François", "Amélie", "Simon"];
            string[] lastNames = ["Wouters", "Dupont", "Goossens", "Mertens", "Hermans", "Lemaire", "Willems",
                "Jacobs", "Lefebvre", "Maes", "Michel", "Dubois", "Simon", "Laurent", "Vermeulen", "Leclercq",
                "Fontaine", "Smets", "Renson", "Bertrand", "Collignon", "Delvaux"];
            string[] methods = [PaymentMethods.Card, PaymentMethods.Cash, PaymentMethods.Online, PaymentMethods.QrCode];
            var activities = new[] { Aquabike, Aquagym, Aquapower };

            var extras = new List<(ApplicationUser User, ClientSubscription Subscription)>();
            for (var index = 0; index < firstNames.Length; index++)
            {
                var user = await CreateUser(firstNames[index], lastNames[index],
                    $"{Slug(firstNames[index])}.{Slug(lastNames[index])}", AppRole.Client, listed: false);
                var activityId = activities[index % activities.Length];
                var activityPlans = plans.Where(plan => plan.ActivityId == activityId && plan.SecondaryActivityId == null
                    && plan.IsActive && plan.CreditsGranted > 1).ToList();
                var plan = activityPlans[random.Next(activityPlans.Count)];
                var start = today.AddDays(-random.Next(5, Math.Max(6, Math.Min(plan.ValidityDays - 10, 100))));
                var subscription = Subscribe(user, activityId, plan.Name, start, methods[random.Next(methods.Length)]);
                extras.Add((user, subscription));

                var candidates = sessions
                    .Where(session => session.ActivityId == activityId
                        && session.StartsAtUtc >= subscription.StartsAtUtc
                        && session.StartsAtUtc < subscription.ExpiresAtUtc
                        && session.StartsAtUtc < now.AddDays(21)
                        && session.Status != SessionStatus.Cancelled
                        && !reservedSessions.Contains(session.Id))
                    .ToList();
                var wanted = Math.Min(plan.CreditsGranted - 1, random.Next(3, 9));
                foreach (var session in candidates.OrderBy(_ => random.Next()).Take(wanted).OrderBy(session => session.StartsAtUtc))
                {
                    if (Free(session) < 1) continue;
                    var attendance = random.Next(10) == 0 ? "Absent" : "Present";
                    Book(user, session, subscription, attendance);
                }
            }

            // Séance complète : samedi prochain 10h30 Aquabike.
            foreach (var (user, subscription) in extras.Where(item => item.Subscription.SubscriptionPlan.ActivityId == Aquabike))
            {
                if (Free(fullSession) < 1) break;
                Book(user, fullSession, subscription);
            }
            foreach (var (user, _) in extras.Where(item => item.Subscription.SubscriptionPlan.ActivityId != Aquabike))
            {
                if (Free(fullSession) < 1) break;
                UnitPayment(Book(user, fullSession, null), user);
            }
            return extras.Select(item => item.User).ToList();
        }

        /// <summary>
        /// Séances des 3 prochains jours : au moins 8 participants (ou complètes), pour que le contrôle
        /// automatique « participants insuffisants » n’annule rien pendant la démo. Les figurants
        /// ajoutés paient leur place à l’unité.
        /// </summary>
        private void FillUpcomingSessions(List<ApplicationUser> extras, IEnumerable<Session> alsoFill)
        {
            var targets = sessions
                .Where(session => session.StartsAtUtc > now && session.StartsAtUtc < now.AddDays(3)
                    && session.Status != SessionStatus.Cancelled)
                .Concat(alsoFill)
                .Distinct()
                .ToList();
            foreach (var session in targets)
            {
                var wanted = Math.Min(session.Capacity, 8);
                foreach (var user in extras.OrderBy(_ => random.Next()))
                {
                    if (session.Capacity - Free(session) >= wanted) break;
                    if (booked.Contains((user.Id, session.Id))) continue;
                    UnitPayment(Book(user, session, null), user);
                }
            }
        }

        // ───────────────────────────── Outils ─────────────────────────────

        private async Task<ApplicationUser> CreateUser(
            string firstName, string lastName, string login, AppRole role, bool listed = true)
        {
            var email = login + Domain;
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName,
                BirthDate = new DateOnly(1960 + random.Next(0, 45), random.Next(1, 13), random.Next(1, 29)),
                Address = $"Rue des Tilleuls {random.Next(1, 180)}, 1348 Louvain-la-Neuve",
                PhoneNumber = $"+32 47{random.Next(0, 10)} {random.Next(10, 100)} {random.Next(10, 100)} {random.Next(10, 100)}",
                SmsContactConsent = random.Next(2) == 0
            };
            var created = await userManager.CreateAsync(user, Password);
            if (!created.Succeeded)
                throw new InvalidOperationException($"Impossible de créer {email} : "
                    + string.Join(", ", created.Errors.Select(error => error.Description)));
            await userManager.AddToRoleAsync(user, role.ToString());
            if (listed) Accounts.Add((email, role.ToString()));
            return user;
        }

        private ClientSubscription Subscribe(
            ApplicationUser user, int activityId, string planName, DateOnly startDate, string method,
            ClientSubscription? previous = null)
        {
            var plan = plans.Single(candidate => candidate.ActivityId == activityId && candidate.Name == planName);
            var purchasedAt = Utc(startDate, "10:15");
            var startsAt = previous?.ExpiresAtUtc ?? purchasedAt;
            var subscription = new ClientSubscription
            {
                UserId = user.Id,
                SubscriptionPlanId = plan.Id,
                SubscriptionPlan = plan,
                PurchasedAtUtc = purchasedAt,
                StartsAtUtc = startsAt,
                ExpiresAtUtc = startsAt.AddDays(plan.ValidityDays),
                CreditsRemaining = plan.CreditsGranted,
                Status = SubscriptionStatuses.Active,
                PreviousSubscription = previous
            };
            db.ClientSubscriptions.Add(subscription);
            var atDesk = PaymentMethods.IsDesk(method);
            db.Payments.Add(new Payment
            {
                ClientSubscription = subscription,
                UserId = user.Id,
                SubscriptionPlanId = plan.Id,
                AmountCents = plan.PriceCents,
                Method = method,
                Status = PaymentStatuses.Paid,
                CreatedAtUtc = purchasedAt,
                PaidAtUtc = purchasedAt,
                ProviderSessionId = atDesk ? null : "demo_" + Guid.NewGuid().ToString("N")[..16],
                RecordedByUserId = atDesk ? manager.Id : null
            });
            chains.Add((user.Id, activityId));
            return subscription;
        }

        private Reservation Book(ApplicationUser user, Session session, ClientSubscription? subscription, string? attendance = "Present")
        {
            if (!booked.Add((user.Id, session.Id)))
                throw new InvalidOperationException($"{user.Email} est déjà inscrit à la séance {session.Id}.");
            var reservedAt = session.StartsAtUtc.AddDays(-random.Next(1, 6)).AddHours(-random.Next(0, 10));
            if (reservedAt > now) reservedAt = now.AddHours(-random.Next(1, 30));
            // Les séances d’aujourd’hui gardent leurs présences à encoder (démo de l’étudiant).
            var past = IsPast(session) && DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(session.StartsAtUtc, Brussels).DateTime) < today;
            var reservation = new Reservation
            {
                Session = session,
                SessionId = session.Id,
                UserId = user.Id,
                ClientSubscription = subscription,
                ReservedAtUtc = reservedAt,
                Status = ReservationStatuses.Confirmed,
                AttendanceStatus = past ? attendance : null,
                AttendanceMarkedByUserId = past && attendance is not null ? student.Id : null,
                AttendanceMarkedAtUtc = past && attendance is not null ? session.StartsAtUtc.AddMinutes(5) : null
            };
            db.Reservations.Add(reservation);
            Take(session, 1);
            return reservation;
        }

        private void Cancel(Reservation reservation, Session session, bool late)
        {
            reservation.AttendanceStatus = null;
            reservation.AttendanceMarkedByUserId = null;
            reservation.AttendanceMarkedAtUtc = null;
            reservation.CancelledByUserId = reservation.UserId;
            if (late)
            {
                reservation.Status = ReservationStatuses.LateCancelled;
                reservation.CancelledAtUtc = session.StartsAtUtc.AddHours(-2);
            }
            else
            {
                reservation.Status = ReservationStatuses.Cancelled;
                reservation.CancelledAtUtc = session.StartsAtUtc.AddDays(-3);
            }
            Release(session);
        }

        /// <summary>Place payée en ligne à l’unité (17 €), comme une réservation sans abonnement.</summary>
        private void UnitPayment(Reservation reservation, ApplicationUser user)
        {
            db.Payments.Add(new Payment
            {
                Reservation = reservation,
                UserId = user.Id,
                AmountCents = SingleSessionPriceCents * reservation.PartySize,
                Method = PaymentMethods.Online,
                Status = PaymentStatuses.Paid,
                CreatedAtUtc = reservation.ReservedAtUtc,
                PaidAtUtc = reservation.ReservedAtUtc.AddMinutes(2),
                ProviderSessionId = "demo_" + Guid.NewGuid().ToString("N")[..16]
            });
        }

        private void Adjust(ClientSubscription subscription, string kind, DateTimeOffset expiresBefore,
            string reason, string comment, DateTimeOffset at, ApplicationUser? performedBy)
        {
            db.SubscriptionAdjustments.Add(new SubscriptionAdjustment
            {
                ClientSubscription = subscription,
                Kind = kind,
                CreditsBefore = subscription.CreditsRemaining,
                CreditsAfter = subscription.CreditsRemaining,
                CreditsDelta = 0,
                ExpiresBeforeUtc = expiresBefore,
                ExpiresAfterUtc = subscription.ExpiresAtUtc,
                DaysDelta = (int)Math.Round((subscription.ExpiresAtUtc - expiresBefore).TotalDays),
                Reason = reason,
                Comment = comment,
                PerformedByUserId = performedBy?.Id,
                CreatedAtUtc = at
            });
        }

        private void Notify(ApplicationUser user, string title, string message, int daysAgo, bool read = false)
        {
            var createdAt = Utc(today.AddDays(daysAgo), "10:20");
            db.Notifications.Add(new Notification
            {
                UserId = user.Id,
                Title = title,
                Message = message,
                CreatedAtUtc = createdAt,
                ReadAtUtc = read ? createdAt.AddHours(2) : null
            });
        }

        /// <summary>Séances d’une activité aux jours et à l’heure donnés (heure de Bruxelles), à partir d’une date.</summary>
        private List<Session> Series(int activityId, string localTime, DayOfWeek[] days, DateOnly from)
        {
            var time = TimeOnly.Parse(localTime);
            return sessions
                .Where(session => session.ActivityId == activityId && session.CancellationReason == null)
                .Select(session => (Session: session, Local: TimeZoneInfo.ConvertTime(session.StartsAtUtc, Brussels)))
                .Where(item => days.Contains(item.Local.DayOfWeek)
                    && TimeOnly.FromDateTime(item.Local.DateTime) == time
                    && DateOnly.FromDateTime(item.Local.DateTime) >= from)
                .Select(item => item.Session)
                .ToList();
        }

        private bool IsPast(Session session) => session.StartsAtUtc < now;
        private bool IsFuture(Session session) => session.StartsAtUtc > now.AddHours(1);
        private int Free(Session session) => session.Capacity - occupancy.GetValueOrDefault(session.Id);
        private void Take(Session session, int places) => occupancy[session.Id] = occupancy.GetValueOrDefault(session.Id) + places;
        private void Release(Session session) => occupancy[session.Id] = occupancy.GetValueOrDefault(session.Id) - 1;

        private static DateTimeOffset Utc(DateOnly date, string localTime)
        {
            var local = date.ToDateTime(TimeOnly.Parse(localTime), DateTimeKind.Unspecified);
            return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Brussels));
        }

        private static string Slug(string value) =>
            new(value.Normalize(NormalizationForm.FormD)
                .Where(character => char.IsLetter(character) && character < 128)
                .Select(char.ToLowerInvariant)
                .ToArray());

        private static byte[] FakePdf(string text) => Encoding.ASCII.GetBytes(
            "%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n"
            + "3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 595 842]/Contents 4 0 R/Resources<</Font<</F1 5 0 R>>>>>>endobj\n"
            + $"4 0 obj<</Length {44 + text.Length}>>stream\nBT /F1 18 Tf 72 760 Td ({text}) Tj ET\nendstream endobj\n"
            + "5 0 obj<</Type/Font/Subtype/Type1/BaseFont/Helvetica>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF");
    }
}
