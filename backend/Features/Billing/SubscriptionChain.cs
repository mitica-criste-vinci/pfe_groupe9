using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

/// <summary>
/// Abonnements anticipés et combinés : enchaînement des abonnements d’un client.
///
/// Un abonnement couvre une activité (Aquabike…) ou deux pour un combiné (5 Aquabike + 5 Aquapower :
/// les séances sont partagées moitié-moitié, chaque moitié n’est utilisable que pour son activité).
///
/// Règles (une seule fonction de calcul, relancée après chaque changement) :
/// - les réservations sont réparties dans l’ordre des dates de séance ; chacune va dans le plus
///   ancien abonnement qui couvre son activité, dont la période couvre la séance et qui a encore
///   une séance libre pour cette activité ;
/// - un abonnement acheté par anticipation (PreviousSubscriptionId) commence quand le précédent n’a
///   plus de séance libre pour les activités qu’ils ont en commun (début = date de cette dernière
///   séance), ou à la fin du précédent ; sa fin = début + durée de la formule + prolongations.
///   Ex. combiné → Aquabike : l’Aquabike commence quand la moitié Aquabike du combiné est pleine ;
///   les séances Aquapower du combiné restent utilisables jusqu’à sa fin ;
/// - les crédits restants = total de l’abonnement − séances qui lui sont attribuées.
///
/// Un combiné ne coexiste jamais avec un abonnement Aquabike ou Aquapower : <see cref="CheckPurchase"/>
/// n’autorise que l’achat anticipé à la suite.
/// </summary>
public static class SubscriptionChain
{
    /// <summary>L’achat anticipé est possible dans les 14 derniers jours de l’abonnement…</summary>
    public const int AnticipationWindowDays = 14;
    /// <summary>… ou dès qu’il ne reste que 2 séances pas encore passées (toutes activités confondues).</summary>
    public const int AnticipationRemainingSessions = 2;

    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    // ───────────────────────────── Calcul pur ─────────────────────────────

    /// <param name="Credits">Séances par activité (une entrée, ou deux pour un combiné).</param>
    public sealed record ChainSubscription(
        int Id,
        int? PreviousId,
        DateTimeOffset StoredStart,
        DateTimeOffset StoredExpires,
        int ValidityDays,
        int ExtraDays,
        IReadOnlyDictionary<int, int> Credits,
        // Prévente : un abonnement acheté à la suite ne commence jamais avant le lancement de ses
        // activités ni la sortie du combiné (voir ActivityLaunch).
        DateTimeOffset? NotBefore = null)
    {
        public int TotalCredits => Credits.Values.Sum();
        public bool Covers(int activityId) => Credits.ContainsKey(activityId);
    }

    public sealed record ChainItem(int Key, int ActivityId, DateTimeOffset SessionStart, int PartySize);

    public sealed record ChainPeriod(DateTimeOffset Start, DateTimeOffset Expires, IReadOnlyDictionary<int, int> UsedByActivity)
    {
        public int Used => UsedByActivity.Values.Sum();
        public int UsedFor(int activityId) => UsedByActivity.GetValueOrDefault(activityId);
    }

    public sealed record ChainResult(
        IReadOnlyDictionary<int, int?> Allocation,
        IReadOnlyDictionary<int, ChainPeriod> Periods)
    {
        public int UnallocatedCount => Allocation.Values.Count(id => id is null);
    }

    private sealed class State(ChainSubscription subscription)
    {
        public ChainSubscription Subscription { get; } = subscription;
        public bool Resolved { get; set; }
        public DateTimeOffset Start { get; set; }
        public DateTimeOffset Expires { get; set; }
        public Dictionary<int, int> Used { get; } = subscription.Credits.Keys.ToDictionary(key => key, _ => 0);

        public bool HasRoomFor(int activityId, int partySize) =>
            Subscription.Credits.TryGetValue(activityId, out var credits) && credits - Used[activityId] >= partySize;
    }

    /// <param name="subscriptions">Abonnements du client, du plus ancien achat au plus récent.</param>
    public static ChainResult Compute(IReadOnlyList<ChainSubscription> subscriptions, IEnumerable<ChainItem> items)
    {
        var states = subscriptions.Select(subscription => new State(subscription)).ToList();
        var byId = states.ToDictionary(state => state.Subscription.Id);
        var nextOf = new Dictionary<int, State>();

        foreach (var state in states)
        {
            if (state.Subscription.PreviousId is int previousId && byId.ContainsKey(previousId))
            {
                nextOf[previousId] = state;
            }
            else
            {
                state.Resolved = true;
                state.Start = state.Subscription.StoredStart;
                state.Expires = state.Subscription.StoredExpires;
            }
        }

        void Open(State state, DateTimeOffset start)
        {
            if (state.Subscription.NotBefore is { } notBefore && start < notBefore) start = notBefore;
            state.Resolved = true;
            state.Start = start;
            state.Expires = start.AddDays(state.Subscription.ValidityDays + state.Subscription.ExtraDays);
        }

        // Un abonnement anticipé démarre à la fin du précédent si celui-ci s’est terminé sans être plein.
        void OpenAfterExpiredPrevious(DateTimeOffset? before)
        {
            foreach (var state in states.Where(state => !state.Resolved))
            {
                var previous = byId[state.Subscription.PreviousId!.Value];
                if (previous.Resolved && (before is null || previous.Expires < before))
                    Open(state, previous.Expires);
            }
        }

        var allocation = new Dictionary<int, int?>();
        foreach (var item in items.OrderBy(item => item.SessionStart).ThenBy(item => item.Key))
        {
            OpenAfterExpiredPrevious(item.SessionStart);

            var target = states.FirstOrDefault(state => state.Resolved
                && state.Start <= item.SessionStart
                && item.SessionStart <= state.Expires
                && state.HasRoomFor(item.ActivityId, item.PartySize));

            allocation[item.Key] = target?.Subscription.Id;
            if (target is null) continue;

            target.Used[item.ActivityId] += item.PartySize;

            // Le suivant commence quand le précédent n’a plus de place pour les activités qu’ils partagent.
            if (nextOf.TryGetValue(target.Subscription.Id, out var next) && !next.Resolved)
            {
                var shared = next.Subscription.Credits.Keys.Where(target.Subscription.Covers).ToList();
                if (shared.Count > 0 && shared.All(activityId => !target.HasRoomFor(activityId, 1)))
                    Open(next, item.SessionStart);
            }
        }

        OpenAfterExpiredPrevious(null);

        return new ChainResult(
            allocation,
            states.ToDictionary(
                state => state.Subscription.Id,
                state => new ChainPeriod(state.Start, state.Expires, state.Used)));
    }

    /// <summary>
    /// Séances par activité d’une formule. Pour un combiné, le total est partagé moitié-moitié
    /// (une séance ajoutée en plus va à l’activité principale).
    /// </summary>
    public static Dictionary<int, int> CreditsByActivity(SubscriptionPlan plan, int extraCredits = 0) =>
        CreditsByActivity(plan.ActivityId, plan.SecondaryActivityId, plan.CreditsGranted + extraCredits);

    public static Dictionary<int, int> CreditsByActivity(int activityId, int? secondaryActivityId, int totalCredits) =>
        secondaryActivityId is int secondary
            ? new Dictionary<int, int> { [activityId] = totalCredits - totalCredits / 2, [secondary] = totalCredits / 2 }
            : new Dictionary<int, int> { [activityId] = totalCredits };

    // ───────────────────────────── Chargement ─────────────────────────────

    private sealed record Loaded(
        List<ClientSubscription> Subscriptions,
        List<ChainSubscription> Chain,
        List<Reservation> Reservations)
    {
        public IEnumerable<ChainItem> Items => Reservations.Select(reservation => new ChainItem(
            reservation.Id, reservation.Session.ActivityId, reservation.Session.StartsAtUtc, CreditsOf(reservation)));

        public ChainSubscription? NextOf(int subscriptionId) =>
            Chain.FirstOrDefault(candidate => candidate.PreviousId == subscriptionId);
    }

    /// <summary>
    /// Séances d’abonnement prises par une réservation : le client seul (ou son groupe), sans ses
    /// invités, qui sont payés en ligne à l’unité.
    /// </summary>
    public static int CreditsOf(Reservation reservation) => reservation.PartySize - reservation.InvitedCount;

    /// <summary>Réservations qui consomment un crédit : actives, ou annulées hors délai.</summary>
    public static bool ConsumesCredit(Reservation reservation) =>
        reservation.CancelledAtUtc is null || reservation.Status == ReservationStatuses.LateCancelled;

    /// <summary>Tous les abonnements actifs du client : un combiné relie deux activités.</summary>
    /// <summary>Lancement des activités de la formule et sortie d’un combiné : le plus tardif, s’il y en a un.</summary>
    private static DateTimeOffset? NotBefore(SubscriptionPlan plan)
    {
        var dates = new[] { plan.Activity.StartsOn, plan.SecondaryActivity?.StartsOn,
            plan.SecondaryActivityId is null ? null : plan.AvailableFrom }.OfType<DateOnly>().ToList();
        return dates.Count == 0 ? null : ActivityLaunch.StartUtc(dates.Max());
    }

    private static async Task<Loaded> Load(ApplicationDbContext db, string userId, bool tracking, CancellationToken ct)
    {
        var subscriptionsQuery = db.ClientSubscriptions
            .Include(subscription => subscription.SubscriptionPlan).ThenInclude(plan => plan.Activity)
            .Include(subscription => subscription.SubscriptionPlan).ThenInclude(plan => plan.SecondaryActivity)
            .Where(subscription => subscription.UserId == userId
                && subscription.Status == SubscriptionStatuses.Active)
            .OrderBy(subscription => subscription.PurchasedAtUtc)
            .ThenBy(subscription => subscription.Id);
        var subscriptions = tracking
            ? await subscriptionsQuery.ToListAsync(ct)
            : await subscriptionsQuery.AsNoTracking().ToListAsync(ct);

        var ids = subscriptions.Select(subscription => subscription.Id).ToList();
        var adjustments = await db.SubscriptionAdjustments
            .AsNoTracking()
            .Where(adjustment => ids.Contains(adjustment.ClientSubscriptionId))
            .Select(adjustment => new
            {
                adjustment.ClientSubscriptionId,
                adjustment.Kind,
                adjustment.Reason,
                adjustment.CreditsDelta,
                adjustment.DaysDelta
            })
            .ToListAsync(ct);

        var reservationsQuery = db.Reservations
            .Include(reservation => reservation.Session)
            .Where(reservation => reservation.UserId == userId
                && reservation.ClientSubscriptionId != null
                && ids.Contains(reservation.ClientSubscriptionId.Value)
                && (reservation.CancelledAtUtc == null || reservation.Status == ReservationStatuses.LateCancelled));
        var reservations = tracking
            ? await reservationsQuery.ToListAsync(ct)
            : await reservationsQuery.AsNoTracking().ToListAsync(ct);

        var chain = subscriptions.Select(subscription => new ChainSubscription(
                subscription.Id,
                subscription.PreviousSubscriptionId,
                subscription.StartsAtUtc,
                subscription.ExpiresAtUtc,
                subscription.SubscriptionPlan.ValidityDays,
                adjustments
                    .Where(a => a.ClientSubscriptionId == subscription.Id && a.Kind == AdjustmentKinds.Extension)
                    .Sum(a => a.DaysDelta),
                CreditsByActivity(subscription.SubscriptionPlan, adjustments
                    .Where(a => a.ClientSubscriptionId == subscription.Id
                        && a.Kind == AdjustmentKinds.Credits
                        && a.Reason != AdjustmentReasons.ReservationCancelled)
                    .Sum(a => a.CreditsDelta)),
                NotBefore(subscription.SubscriptionPlan)))
            .ToList();

        return new Loaded(subscriptions, chain, reservations);
    }

    // ───────────────────────────── Mise à jour ─────────────────────────────

    /// <summary>
    /// Recalcule tous les abonnements du client et met à jour les entités suivies (dates des
    /// abonnements anticipés, crédits restants, abonnement de chaque réservation). L’appelant
    /// enregistre ensuite. Les changements déjà faits sur le contexte doivent avoir été enregistrés.
    /// </summary>
    /// <param name="activityId">Conservé pour les appelants ; tous les abonnements du client sont recalculés.</param>
    public static async Task<ChainResult> Recalculate(
        ApplicationDbContext db, string userId, int activityId, CancellationToken ct)
    {
        var loaded = await Load(db, userId, tracking: true, ct);
        var result = Compute(loaded.Chain, loaded.Items);

        foreach (var reservation in loaded.Reservations)
        {
            if (result.Allocation[reservation.Id] is int subscriptionId)
                reservation.ClientSubscriptionId = subscriptionId;
        }

        foreach (var subscription in loaded.Subscriptions)
        {
            var link = loaded.Chain.Single(item => item.Id == subscription.Id);
            var period = result.Periods[subscription.Id];
            if (subscription.PreviousSubscriptionId is not null)
            {
                subscription.StartsAtUtc = period.Start;
                subscription.ExpiresAtUtc = period.Expires;
            }

            // Une réservation qui n’a pu être placée nulle part reste comptée sur son abonnement actuel.
            var stranded = loaded.Reservations
                .Where(reservation => result.Allocation[reservation.Id] is null
                    && reservation.ClientSubscriptionId == subscription.Id)
                .Sum(reservation => CreditsOf(reservation));
            subscription.CreditsRemaining = Math.Max(0, link.TotalCredits - period.Used - stranded);
        }

        return result;
    }

    /// <summary>Recalcule les abonnements du propriétaire de cet abonnement.</summary>
    public static async Task Recalculate(ApplicationDbContext db, int subscriptionId, CancellationToken ct)
    {
        var owner = await db.ClientSubscriptions
            .Where(subscription => subscription.Id == subscriptionId)
            .Select(subscription => new { subscription.UserId, subscription.SubscriptionPlan.ActivityId })
            .SingleOrDefaultAsync(ct);
        if (owner is not null)
            await Recalculate(db, owner.UserId, owner.ActivityId, ct);
    }

    // ───────────────────────────── Simulation d’une réservation ─────────────────────────────

    public sealed record ProbeResult(int SubscriptionId, string PlanName, int CreditsRemaining, DateTimeOffset ExpiresAtUtc);

    /// <summary>
    /// Sans rien écrire : quel abonnement paierait cette séance si le client la réservait ?
    /// Renvoie null si aucun abonnement ne peut la prendre, ou si l’ajouter priverait de crédit
    /// une réservation déjà faite.
    /// </summary>
    public static async Task<ProbeResult?> Probe(
        ApplicationDbContext db, string userId, int activityId, DateTimeOffset sessionStart, int partySize,
        int? ignoredReservationId, CancellationToken ct)
    {
        var loaded = await Load(db, userId, tracking: false, ct);
        if (!loaded.Chain.Any(subscription => subscription.Covers(activityId))) return null;

        var items = loaded.Items.Where(item => item.Key != ignoredReservationId).ToList();
        var baseline = Compute(loaded.Chain, items);

        const int probeKey = -1;
        var withProbe = Compute(loaded.Chain, items.Append(new ChainItem(probeKey, activityId, sessionStart, partySize)));
        if (withProbe.Allocation[probeKey] is not int subscriptionId) return null;
        // Refusé si la nouvelle réservation laisse sans crédit une réservation déjà faite.
        if (withProbe.UnallocatedCount > baseline.UnallocatedCount) return null;

        // Séances encore disponibles pour cette activité : celles de l’abonnement choisi et des
        // abonnements anticipés qui le suivent. Une séance réservée plus tôt que les autres prend
        // le crédit de l’ancien abonnement, et une réservation plus tardive passe sur le suivant :
        // l’ancien peut donc afficher 0 alors que la réservation est possible.
        var remaining = 0;
        for (var link = loaded.Chain.Single(candidate => candidate.Id == subscriptionId);
             link is not null;
             link = loaded.NextOf(link.Id))
        {
            if (link.Credits.TryGetValue(activityId, out var credits))
                remaining += Math.Max(0, credits - baseline.Periods[link.Id].UsedFor(activityId));
        }

        var subscription = loaded.Subscriptions.Single(candidate => candidate.Id == subscriptionId);
        return new ProbeResult(
            subscriptionId,
            subscription.SubscriptionPlan.Name,
            remaining,
            baseline.Periods[subscriptionId].Expires);
    }

    // ───────────────────────────── Achat ─────────────────────────────

    public sealed record PurchaseDecision(bool Allowed, int? PreviousSubscriptionId, DateTimeOffset? AvailableFromUtc, string? Message)
    {
        public static readonly PurchaseDecision Immediate = new(true, null, null, null);
    }

    /// <summary>Activités couvertes par une formule (une, ou deux pour un combiné).</summary>
    public static IReadOnlyList<int> ActivitiesOf(SubscriptionPlan plan) =>
        plan.SecondaryActivityId is int secondary ? [plan.ActivityId, secondary] : [plan.ActivityId];

    /// <summary>Nom affiché d’une formule : « abonnement Aquabike » ou « combiné Aquabike + Aquapower ».</summary>
    public static string ProductName(SubscriptionPlan plan) =>
        plan.SecondaryActivity is { } secondary
            ? $"combiné {plan.Activity.Name} + {secondary.Name}"
            : $"abonnement {plan.Activity.Name}";

    /// <summary>
    /// Peut-on acheter une formule couvrant ces activités, et prolonge-t-elle un abonnement en cours ?
    /// Sont concernés les abonnements en cours qui partagent une activité avec la formule
    /// (un combiné Aquabike + Aquapower est donc concerné par un achat Aquabike, et inversement).
    /// - aucun : achat normal ;
    /// - deux abonnements différents (ex. Aquabike et Aquapower avant un combiné) : refusé
    ///   jusqu’à la fin de l’un des deux ;
    /// - un abonnement anticipé attend déjà de commencer : refusé (un seul à la fois) ;
    /// - abonnement en cours : achat anticipé dans ses 14 derniers jours ou quand il ne reste
    ///   que 2 séances pas encore passées ; sinon refusé.
    /// </summary>
    public static async Task<PurchaseDecision> CheckPurchase(
        ApplicationDbContext db, string userId, IReadOnlyCollection<int> activityIds, string productName,
        CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var loaded = await Load(db, userId, tracking: false, ct);
        if (loaded.Subscriptions.Count == 0) return PurchaseDecision.Immediate;

        var result = Compute(loaded.Chain, loaded.Items);

        int Passed(ChainSubscription subscription) => loaded.Reservations
            .Where(reservation => result.Allocation[reservation.Id] == subscription.Id
                && reservation.Session.StartsAtUtc <= now)
            .Sum(reservation => CreditsOf(reservation));

        bool IsOver(ChainSubscription subscription) =>
            result.Periods[subscription.Id].Expires <= now || Passed(subscription) >= subscription.TotalCredits;

        ChainSubscription TailOf(ChainSubscription subscription)
        {
            while (loaded.NextOf(subscription.Id) is { } next) subscription = next;
            return subscription;
        }

        string NameOf(ChainSubscription subscription) =>
            ProductName(loaded.Subscriptions.Single(candidate => candidate.Id == subscription.Id).SubscriptionPlan);

        var running = loaded.Chain
            .Where(subscription => subscription.Credits.Keys.Any(activityIds.Contains) && !IsOver(subscription))
            .ToList();
        if (running.Count == 0) return PurchaseDecision.Immediate;

        var tails = running.Select(TailOf).DistinctBy(subscription => subscription.Id).ToList();
        if (tails.Count > 1)
        {
            var list = string.Join(" et ", running.Select(subscription =>
                $"{NameOf(subscription)} (jusqu’au {FormatDate(result.Periods[subscription.Id].Expires)})"));
            return new PurchaseDecision(false, null, null,
                $"Vous avez plusieurs abonnements en cours : {list}. " +
                $"Vous pourrez acheter votre {productName} à la suite de l’un d’eux, une fois l’autre terminé.");
        }

        var tail = tails[0];
        var period = result.Periods[tail.Id];

        if (!tail.Credits.Keys.Any(activityIds.Contains))
        {
            var blocking = running.First();
            return new PurchaseDecision(false, null, null,
                $"Votre {NameOf(blocking)} est en cours jusqu’au {FormatDate(result.Periods[blocking.Id].Expires)}. " +
                $"Vous pourrez acheter votre {productName} ensuite.");
        }

        if (period.Start > now)
            return new PurchaseDecision(false, null, null,
                $"Votre prochain {NameOf(tail)} est déjà acheté : il commencera le {FormatDate(period.Start)}. " +
                "Un seul abonnement peut être acheté à l’avance.");

        var availableFrom = period.Expires.AddDays(-AnticipationWindowDays);
        var notPassed = tail.TotalCredits - Passed(tail);
        if (now >= availableFrom || notPassed <= AnticipationRemainingSessions)
            return new PurchaseDecision(true, tail.Id, null, null);

        return new PurchaseDecision(false, null, availableFrom,
            $"Votre {NameOf(tail)} est en cours (valable jusqu’au {FormatDate(period.Expires)}). " +
            $"Vous pourrez acheter votre {productName} à la suite à partir du {FormatDate(availableFrom)}, " +
            $"ou dès qu’il ne vous restera plus que {AnticipationRemainingSessions} séances.");
    }

    /// <summary>Achat d’une formule (Activity et SecondaryActivity doivent être chargées).</summary>
    public static Task<PurchaseDecision> CheckPurchase(
        ApplicationDbContext db, string userId, SubscriptionPlan plan, CancellationToken ct) =>
        CheckPurchase(db, userId, ActivitiesOf(plan), ProductName(plan), ct);

    private static string FormatDate(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, Brussels).ToString("dd'/'MM'/'yyyy");
}
