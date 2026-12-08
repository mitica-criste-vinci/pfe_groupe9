using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

/// <summary>
/// Abonnements anticipés : enchaînement des abonnements d’un client pour une activité.
///
/// Règles (une seule fonction de calcul, relancée après chaque changement) :
/// - les réservations sont réparties dans l’ordre des dates de séance ; chacune va dans le plus
///   ancien abonnement qui a encore un crédit et dont la période couvre la séance ;
/// - un abonnement acheté par anticipation (PreviousSubscriptionId) ne commence que lorsque le
///   précédent est complet (début = date de sa dernière séance) ou terminé (début = sa fin) ;
///   sa fin = début + durée de la formule + prolongations ;
/// - les crédits restants = total de l’abonnement − séances qui lui sont attribuées.
///
/// Une annulation de séance, une prolongation ou une nouvelle réservation déplace donc
/// automatiquement les réservations entre l’ancien et le nouvel abonnement.
/// </summary>
public static class SubscriptionChain
{
    /// <summary>L’achat anticipé est possible dans les 14 derniers jours de l’abonnement…</summary>
    public const int AnticipationWindowDays = 14;
    /// <summary>… ou dès qu’il ne reste que 2 séances pas encore passées.</summary>
    public const int AnticipationRemainingSessions = 2;

    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    // ───────────────────────────── Calcul pur ─────────────────────────────

    public sealed record ChainSubscription(
        int Id,
        int? PreviousId,
        DateTimeOffset StoredStart,
        DateTimeOffset StoredExpires,
        int ValidityDays,
        int ExtraDays,
        int TotalCredits);

    public sealed record ChainItem(int Key, DateTimeOffset SessionStart, int PartySize, int? CurrentSubscriptionId);

    public sealed record ChainPeriod(DateTimeOffset Start, DateTimeOffset Expires, int Used);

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
        public int Used { get; set; }
        public bool HasRoomFor(int partySize) => Subscription.TotalCredits - Used >= partySize;
    }

    /// <param name="subscriptions">Abonnements du client pour l’activité, du plus ancien achat au plus récent.</param>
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
            state.Resolved = true;
            state.Start = start;
            state.Expires = start.AddDays(state.Subscription.ValidityDays + state.Subscription.ExtraDays);
        }

        // Un abonnement anticipé démarre à la fin du précédent si celui-ci s’est terminé sans être complet.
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
                && state.HasRoomFor(item.PartySize));

            allocation[item.Key] = target?.Subscription.Id;
            if (target is null) continue;

            target.Used += item.PartySize;
            if (!target.HasRoomFor(1)
                && nextOf.TryGetValue(target.Subscription.Id, out var next)
                && !next.Resolved)
            {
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

    // ───────────────────────────── Chargement ─────────────────────────────

    private sealed record Loaded(
        List<ClientSubscription> Subscriptions,
        List<ChainSubscription> Chain,
        List<Reservation> Reservations)
    {
        public IEnumerable<ChainItem> Items => Reservations.Select(reservation => new ChainItem(
            reservation.Id, reservation.Session.StartsAtUtc, reservation.PartySize, reservation.ClientSubscriptionId));
    }

    /// <summary>Réservations qui consomment un crédit : actives, ou annulées hors délai.</summary>
    public static bool ConsumesCredit(Reservation reservation) =>
        reservation.CancelledAtUtc is null || reservation.Status == ReservationStatuses.LateCancelled;

    private static async Task<Loaded> Load(
        ApplicationDbContext db, string userId, int activityId, bool tracking, CancellationToken ct)
    {
        var subscriptionsQuery = db.ClientSubscriptions
            .Include(subscription => subscription.SubscriptionPlan)
            .Where(subscription => subscription.UserId == userId
                && subscription.SubscriptionPlan.ActivityId == activityId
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
                subscription.SubscriptionPlan.CreditsGranted + adjustments
                    .Where(a => a.ClientSubscriptionId == subscription.Id
                        && a.Kind == AdjustmentKinds.Credits
                        && a.Reason != AdjustmentReasons.ReservationCancelled)
                    .Sum(a => a.CreditsDelta)))
            .ToList();

        return new Loaded(subscriptions, chain, reservations);
    }

    // ───────────────────────────── Mise à jour ─────────────────────────────

    /// <summary>
    /// Recalcule la chaîne et met à jour les entités suivies (dates des abonnements anticipés,
    /// crédits restants, abonnement de chaque réservation). L’appelant enregistre ensuite.
    /// Les changements déjà faits sur le contexte doivent avoir été enregistrés avant l’appel.
    /// </summary>
    public static async Task<ChainResult> Recalculate(
        ApplicationDbContext db, string userId, int activityId, CancellationToken ct)
    {
        var loaded = await Load(db, userId, activityId, tracking: true, ct);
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
                .Sum(reservation => reservation.PartySize);
            subscription.CreditsRemaining = Math.Max(0, link.TotalCredits - period.Used - stranded);
        }

        return result;
    }

    /// <summary>Recalcule la chaîne d’un abonnement donné (même client, même activité).</summary>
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
        var loaded = await Load(db, userId, activityId, tracking: false, ct);
        if (loaded.Subscriptions.Count == 0) return null;

        var items = loaded.Items.Where(item => item.Key != ignoredReservationId).ToList();
        var baseline = Compute(loaded.Chain, items);

        const int probeKey = -1;
        var withProbe = Compute(loaded.Chain, items.Append(new ChainItem(probeKey, sessionStart, partySize, null)));
        if (withProbe.Allocation[probeKey] is not int subscriptionId) return null;
        // Refusé si la nouvelle réservation laisse sans crédit une réservation déjà faite.
        if (withProbe.UnallocatedCount > baseline.UnallocatedCount) return null;

        // Séances encore disponibles pour cette réservation : celles de l’abonnement choisi et des
        // abonnements anticipés qui le suivent. Une séance réservée plus tôt que les autres prend
        // le crédit de l’ancien abonnement, et une réservation plus tardive passe sur le suivant :
        // l’ancien peut donc afficher 0 alors que la réservation est possible.
        var remaining = 0;
        for (int? currentId = subscriptionId; currentId is int id;
             currentId = loaded.Chain.FirstOrDefault(candidate => candidate.PreviousId == id)?.Id)
        {
            var link = loaded.Chain.Single(candidate => candidate.Id == id);
            remaining += Math.Max(0, link.TotalCredits - baseline.Periods[id].Used);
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

    /// <summary>
    /// Peut-on acheter un abonnement pour cette activité, et prolonge-t-il un abonnement en cours ?
    /// - aucun abonnement en cours (fini, expiré ou toutes les séances passées) : achat normal ;
    /// - un abonnement anticipé attend déjà de commencer : refusé (un seul à la fois) ;
    /// - abonnement en cours : achat anticipé dans ses 14 derniers jours ou quand il ne reste
    ///   que 2 séances pas encore passées ; sinon refusé.
    /// </summary>
    public static async Task<PurchaseDecision> CheckPurchase(
        ApplicationDbContext db, string userId, int activityId, string activityName, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var loaded = await Load(db, userId, activityId, tracking: false, ct);
        if (loaded.Subscriptions.Count == 0) return PurchaseDecision.Immediate;

        var result = Compute(loaded.Chain, loaded.Items);
        var tail = loaded.Chain[^1];
        var period = result.Periods[tail.Id];
        var passed = loaded.Reservations
            .Where(reservation => result.Allocation[reservation.Id] == tail.Id
                && reservation.Session.StartsAtUtc <= now)
            .Sum(reservation => reservation.PartySize);

        if (period.Expires <= now || passed >= tail.TotalCredits)
            return PurchaseDecision.Immediate;

        if (period.Start > now)
            return new PurchaseDecision(false, null, null,
                $"Votre prochain abonnement {activityName} est déjà acheté : il commencera le {FormatDate(period.Start)}. " +
                "Un seul abonnement peut être acheté à l’avance.");

        var availableFrom = period.Expires.AddDays(-AnticipationWindowDays);
        var notPassed = tail.TotalCredits - passed;
        if (now >= availableFrom || notPassed <= AnticipationRemainingSessions)
            return new PurchaseDecision(true, tail.Id, null, null);

        return new PurchaseDecision(false, null, availableFrom,
            $"Votre abonnement {activityName} est en cours (valable jusqu’au {FormatDate(period.Expires)}). " +
            $"Vous pourrez acheter le suivant à partir du {FormatDate(availableFrom)}, " +
            $"ou dès qu’il ne vous restera plus que {AnticipationRemainingSessions} séances.");
    }

    private static string FormatDate(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, Brussels).ToString("dd'/'MM'/'yyyy");
}
