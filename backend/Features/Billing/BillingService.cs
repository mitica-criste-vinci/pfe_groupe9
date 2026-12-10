using Kineline.Api.Configuration;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.Email;
using Kineline.Api.Features.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Kineline.Api.Services;

/// <summary>
/// Abonnements et paiements. Une seule règle d’activation pour tous les canaux :
/// un paiement réglé crée immédiatement un abonnement actif, dans la même transaction.
/// Il ne peut donc exister ni paiement réglé sans abonnement, ni abonnement sans paiement.
/// </summary>
public sealed class BillingService(
    ApplicationDbContext db,
    IPaymentProvider provider,
    IOptions<PaymentOptions> options,
    INotificationService notifications,
    IEmailService emailService,
    ILogger<BillingService> logger) : IBillingService
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    // ───────────────────────────── Catalogue ─────────────────────────────

    public async Task<IReadOnlyList<PlanDto>> GetPlans(int? activityId, CancellationToken ct)
    {
        var today = ActivityLaunch.Today(DateTimeOffset.UtcNow);
        var plans = await db.SubscriptionPlans
            .Where(plan => plan.IsActive && plan.Activity.IsActive
                && (plan.SecondaryActivityId != null || plan.AvailableFrom == null || plan.AvailableFrom <= today)
                && (plan.SecondaryActivity == null || plan.SecondaryActivity.IsActive)
                && (activityId == null || plan.ActivityId == activityId || plan.SecondaryActivityId == activityId))
            .OrderBy(plan => plan.ActivityId)
            .ThenBy(plan => plan.SecondaryActivityId != null)
            .ThenBy(plan => plan.CreditsGranted)
            .ThenBy(plan => plan.ValidityDays)
            .Select(plan => new PlanDto(
                plan.Id,
                plan.ActivityId,
                plan.SecondaryActivity != null ? plan.Activity.Name + " + " + plan.SecondaryActivity.Name : plan.Activity.Name,
                plan.Name,
                plan.CreditsGranted,
                plan.ValidityDays,
                plan.PriceCents,
                plan.CreditsGranted > 0 ? plan.PriceCents / plan.CreditsGranted : plan.PriceCents,
                plan.SecondaryActivityId))
            .ToListAsync(ct);
        var planIds = plans.Select(p => p.Id).ToList();
        var dates = await db.SubscriptionPlans
            .Where(plan => planIds.Contains(plan.Id))
            .ToDictionaryAsync(plan => plan.Id, plan => new { plan.AvailableFrom, plan.CreatedAtUtc }, ct);

        var launches = await db.Activities.Where(activity => activity.StartsOn != null)
            .ToDictionaryAsync(activity => activity.Id, activity => activity.StartsOn, ct);
        return plans
            .Select(plan => plan with
            {
                StartsOn = ActivityLaunch.Pending(today, launches.GetValueOrDefault(plan.ActivityId),
                    plan.SecondaryActivityId is int secondary ? launches.GetValueOrDefault(secondary) : null,
                    plan.SecondaryActivityId is null ? null : dates[plan.Id].AvailableFrom),
                IsNew = ActivityLaunch.IsNew(dates[plan.Id].CreatedAtUtc, dates[plan.Id].AvailableFrom, today)
            })
            .ToList();
    }

    // ───────────────────────────── Lecture client ─────────────────────────────

    public async Task<ClientBillingOverview?> GetClientOverview(string userId, CancellationToken ct)
    {
        var client = await db.Users
            .Where(user => user.Id == userId)
            .Select(user => new ClientSummaryDto(user.Id, user.FirstName, user.LastName, user.Email ?? ""))
            .SingleOrDefaultAsync(ct);
        if (client is null) return null;

        await ExpireStalePayments(userId, ct);

        var subscriptions = await LoadSubscriptions(db.ClientSubscriptions.Where(cs => cs.UserId == userId), ct);
        var payments = await LoadPayments(
            db.Payments.Where(payment => payment.UserId == userId && payment.Status != PaymentStatuses.Cancelled),
            take: 50, ct);

        var activities = await db.Activities
            .Where(activity => activity.IsActive)
            .OrderBy(activity => activity.Id)
            .Select(activity => new { activity.Id, activity.Name })
            .ToListAsync(ct);
        var purchase = new List<PurchaseAvailabilityDto>();
        foreach (var activity in activities)
        {
            var decision = await SubscriptionChain.CheckPurchase(db, userId, [activity.Id], $"abonnement {activity.Name}", ct);
            purchase.Add(new PurchaseAvailabilityDto(
                activity.Id,
                decision.Allowed,
                decision.PreviousSubscriptionId is not null,
                decision.AvailableFromUtc,
                decision.Message));
        }

        // Une entrée par paire d’activités vendue en combiné.
        var combos = await db.SubscriptionPlans
            .Where(plan => plan.IsActive && plan.SecondaryActivityId != null)
            .Select(plan => new
            {
                plan.ActivityId,
                SecondaryActivityId = plan.SecondaryActivityId!.Value,
                Name = plan.Activity.Name + " + " + plan.SecondaryActivity!.Name
            })
            .Distinct()
            .ToListAsync(ct);
        foreach (var combo in combos)
        {
            var decision = await SubscriptionChain.CheckPurchase(
                db, userId, [combo.ActivityId, combo.SecondaryActivityId], $"combiné {combo.Name}", ct);
            purchase.Add(new PurchaseAvailabilityDto(
                combo.ActivityId,
                decision.Allowed,
                decision.PreviousSubscriptionId is not null,
                decision.AvailableFromUtc,
                decision.Message,
                combo.SecondaryActivityId));
        }

        return new ClientBillingOverview(client, subscriptions, payments, purchase);
    }

    public async Task<IReadOnlyList<DeskClientDto>> SearchClients(string search, CancellationToken ct)
    {
        var escaped = search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        var pattern = $"%{escaped}%";

        var users = await db.Users
            .Where(user => user.IsActive
                && db.UserRoles.Any(userRole => userRole.UserId == user.Id
                    && db.Roles.Any(role => role.Id == userRole.RoleId && role.Name == "Client"))
                && (EF.Functions.ILike(user.FirstName, pattern)
                    || EF.Functions.ILike(user.LastName, pattern)
                    || EF.Functions.ILike(user.Email!, pattern)
                    || EF.Functions.ILike(user.FirstName + " " + user.LastName, pattern)
                    || EF.Functions.ILike(user.LastName + " " + user.FirstName, pattern)))
            .OrderBy(user => user.LastName).ThenBy(user => user.FirstName)
            .Take(15)
            .Select(user => new { user.Id, user.FirstName, user.LastName, Email = user.Email ?? "" })
            .ToListAsync(ct);

        var ids = users.Select(user => user.Id).ToList();
        var now = DateTimeOffset.UtcNow;
        var active = await LoadSubscriptionsWithOwner(
            db.ClientSubscriptions.Where(cs => ids.Contains(cs.UserId)
                && cs.Status == SubscriptionStatuses.Active
                && cs.ExpiresAtUtc > now
                && cs.CreditsRemaining > 0),
            ct);

        return users.Select(user => new DeskClientDto(
                user.Id, user.FirstName, user.LastName, user.Email,
                active.Where(entry => entry.UserId == user.Id).Select(entry => entry.Subscription).ToList()))
            .ToList();
    }

    // ───────────────────────────── Paiement en ligne / QR ─────────────────────────────

    public async Task<BillingResult<CheckoutStartedDto>> StartCheckout(
        string userId, int planId, string method, string? recordedByUserId, CancellationToken ct)
    {
        if (!PaymentMethods.IsProvider(method))
            return BillingResult<CheckoutStartedDto>.Fail(BillingErrorCode.Invalid, "Moyen de paiement invalide.");

        var plan = await db.SubscriptionPlans.Include(p => p.Activity).Include(p => p.SecondaryActivity)
            .SingleOrDefaultAsync(p => p.Id == planId && p.IsActive && p.Activity.IsActive, ct);
        if (plan is null || !ActivityLaunch.IsOnSale(plan, ActivityLaunch.Today(DateTimeOffset.UtcNow)))
            return BillingResult<CheckoutStartedDto>.Fail(BillingErrorCode.NotFound, "Cette formule n’est pas disponible.");

        if (!await db.Users.AnyAsync(user => user.Id == userId && user.IsActive, ct))
            return BillingResult<CheckoutStartedDto>.Fail(BillingErrorCode.NotFound, "Client introuvable.");

        var decision = await SubscriptionChain.CheckPurchase(db, userId, plan, ct);
        if (!decision.Allowed)
            return BillingResult<CheckoutStartedDto>.Fail(BillingErrorCode.Conflict, decision.Message!);

        var now = DateTimeOffset.UtcNow;

        // Double clic ou retour arrière : on reprend la même page de paiement au lieu d’en créer une autre.
        var reusable = await db.Payments
            .Where(payment => payment.UserId == userId
                && payment.SubscriptionPlanId == planId
                && payment.Method == method
                && payment.Status == PaymentStatuses.Pending
                && payment.ExpiresAtUtc > now.AddMinutes(5)
                && payment.ProviderSessionId != null)
            .OrderByDescending(payment => payment.Id)
            .FirstOrDefaultAsync(ct);
        if (reusable is not null)
            return BillingResult<CheckoutStartedDto>.Ok(new CheckoutStartedDto(
                reusable.Id, reusable.ProviderSessionId!, CheckoutUrl(reusable.ProviderSessionId!), reusable.ExpiresAtUtc!.Value));

        // Un seul paiement en cours par client et par activité : les anciennes tentatives sont annulées.
        await CancelPendingForActivity(userId, plan, "Remplacé par un nouveau paiement.", ct);

        var payment = new Payment
        {
            UserId = userId,
            SubscriptionPlanId = plan.Id,
            AmountCents = plan.PriceCents,
            Method = method,
            Status = PaymentStatuses.Pending,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(options.Value.CheckoutLifetimeMinutes),
            RecordedByUserId = recordedByUserId
        };
        var checkout = provider.CreateCheckout(payment);
        payment.ProviderSessionId = checkout.SessionId;
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);

        return BillingResult<CheckoutStartedDto>.Ok(
            new CheckoutStartedDto(payment.Id, checkout.SessionId, checkout.Url, payment.ExpiresAtUtc.Value));
    }

    public async Task<CheckoutInfoDto?> GetCheckout(string sessionId, CancellationToken ct)
    {
        var payment = await db.Payments
            .Include(p => p.SubscriptionPlan!).ThenInclude(plan => plan.Activity)
            .Include(p => p.SubscriptionPlan!).ThenInclude(plan => plan!.SecondaryActivity)
            .Include(p => p.Reservation!).ThenInclude(reservation => reservation.Session).ThenInclude(session => session.Activity)
            .Include(p => p.User)
            .SingleOrDefaultAsync(p => p.ProviderSessionId == sessionId, ct);
        if (payment?.User is null) return null;

        await ExpireIfStale(payment, ct);
        await ReleaseIfUnpaid(payment, ct);

        // Réservation payée en ligne à l’unité : les invités d’un abonné, ou toutes les places
        // d’un client sans abonnement.
        if (payment.Reservation is { } reservation)
        {
            var withoutSubscription = reservation.ClientSubscriptionId is null;
            var places = withoutSubscription ? reservation.PartySize : reservation.InvitedCount;
            return new CheckoutInfoDto(
                sessionId,
                payment.Id,
                payment.Status,
                payment.Method,
                payment.AmountCents,
                withoutSubscription
                    ? (places == 1 ? "1 séance à l’unité" : $"{places} places · séance à l’unité")
                    : places == 1
                        ? "1 personne invitée · séance à l’unité"
                        : $"{places} personnes invitées · séance à l’unité",
                reservation.Session.Activity.Name,
                places,
                0,
                $"{payment.User.FirstName} {Initial(payment.User.LastName)}",
                payment.ExpiresAtUtc,
                payment.FailureReason,
                withoutSubscription ? CheckoutKinds.SingleSession : CheckoutKinds.Reservation,
                reservation.Session.StartsAtUtc,
                reservation.Session.DurationMinutes);
        }

        if (payment.SubscriptionPlan is null) return null;
        var plan = payment.SubscriptionPlan;
        return new CheckoutInfoDto(
            sessionId,
            payment.Id,
            payment.Status,
            payment.Method,
            payment.AmountCents,
            plan.Name,
            plan.SecondaryActivity is not null ? $"{plan.Activity.Name} + {plan.SecondaryActivity.Name}" : plan.Activity.Name,
            plan.CreditsGranted,
            plan.ValidityDays,
            // Page publique (QR scanné par un proche) : on n’expose que le prénom et l’initiale.
            $"{payment.User.FirstName} {Initial(payment.User.LastName)}",
            payment.ExpiresAtUtc,
            payment.FailureReason);
    }

    /// <summary>
    /// Équivalent du webhook du prestataire : appelé quand le paiement est accepté ou refusé.
    /// Idempotent : un second appel pour une session déjà réglée renvoie simplement l’état actuel.
    /// </summary>
    public async Task<BillingResult<PaymentStatusDto>> CompleteCheckout(
        string sessionId, bool succeeded, string? instrument, CancellationToken ct)
    {
        var payment = await db.Payments.SingleOrDefaultAsync(p => p.ProviderSessionId == sessionId, ct);
        if (payment is null)
            return BillingResult<PaymentStatusDto>.Fail(BillingErrorCode.NotFound, "Paiement introuvable.");

        await ExpireIfStale(payment, ct);

        if (payment.Status == PaymentStatuses.Pending)
        {
            if (succeeded && payment.ReservationId is not null)
            {
                await SettleReservationPayment(payment.Id, ct);
            }
            else if (succeeded)
            {
                await SettleProviderPayment(payment.Id, ct);
            }
            else
            {
                payment.Status = PaymentStatuses.Failed;
                payment.FailureReason = "Le paiement a été refusé par la banque.";
                await db.SaveChangesAsync(ct);
            }
        }

        await ReleaseIfUnpaid(payment, ct);

        logger.LogInformation("Checkout {SessionId} completed ({Instrument}): {Succeeded}", sessionId, instrument, succeeded);
        return BillingResult<PaymentStatusDto>.Ok((await BuildStatus(payment.Id, ct))!);
    }

    public async Task<BillingResult<PaymentStatusDto>> GetPaymentStatus(
        int paymentId, string requesterId, bool requesterIsStaff, CancellationToken ct)
    {
        var payment = await db.Payments.SingleOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null || (!requesterIsStaff && payment.UserId != requesterId))
            return BillingResult<PaymentStatusDto>.Fail(BillingErrorCode.NotFound, "Paiement introuvable.");

        await ExpireIfStale(payment, ct);
        return BillingResult<PaymentStatusDto>.Ok((await BuildStatus(paymentId, ct))!);
    }

    public async Task<BillingResult<PaymentStatusDto>> CancelPending(int paymentId, CancellationToken ct)
    {
        var payment = await db.Payments.SingleOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null)
            return BillingResult<PaymentStatusDto>.Fail(BillingErrorCode.NotFound, "Paiement introuvable.");
        if (payment.Status != PaymentStatuses.Pending)
            return BillingResult<PaymentStatusDto>.Fail(BillingErrorCode.Conflict, "Ce paiement n’est plus en attente.");

        payment.Status = PaymentStatuses.Cancelled;
        payment.FailureReason = "Annulé à l’accueil.";
        await db.SaveChangesAsync(ct);
        await ReleaseIfUnpaid(payment, ct);
        return BillingResult<PaymentStatusDto>.Ok((await BuildStatus(paymentId, ct))!);
    }

    // ───────────────────────────── Encaissement à l’accueil ─────────────────────────────

    public async Task<BillingResult<DeskSaleResponse>> SellAtDesk(
        string staffUserId, DeskSaleRequest request, CancellationToken ct)
    {
        if (!PaymentMethods.IsDesk(request.Method))
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.Invalid, "Choisissez « Espèces » ou « Carte ».");

        var plan = await db.SubscriptionPlans.Include(p => p.Activity).Include(p => p.SecondaryActivity)
            .SingleOrDefaultAsync(p => p.Id == request.PlanId && p.IsActive && p.Activity.IsActive, ct);
        if (plan is null || !ActivityLaunch.IsOnSale(plan, ActivityLaunch.Today(DateTimeOffset.UtcNow)))
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.NotFound, "Cette formule n’est pas disponible.");

        if (request.Method == PaymentMethods.Cash && request.CashReceivedCents is { } received && received < plan.PriceCents)
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.Invalid, "Le montant reçu est inférieur au prix de la formule.");

        if (!await db.Users.AnyAsync(user => user.Id == request.UserId && user.IsActive, ct))
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.NotFound, "Client introuvable.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockClient(request.UserId, ct);

        var decision = await SubscriptionChain.CheckPurchase(db, request.UserId, plan, ct);
        if (!decision.Allowed)
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.Conflict, decision.Message!);

        // Si le client avait commencé à payer en ligne (ou par QR) pour cette activité, on clôture cette tentative.
        await CancelPendingForActivity(request.UserId, plan, "Réglé à l’accueil.", ct);

        var now = DateTimeOffset.UtcNow;
        var subscription = NewSubscription(request.UserId, plan, now, decision.PreviousSubscriptionId);
        var payment = new Payment
        {
            UserId = request.UserId,
            SubscriptionPlanId = plan.Id,
            ClientSubscription = subscription,
            AmountCents = plan.PriceCents,
            Method = request.Method,
            Status = PaymentStatuses.Paid,
            CreatedAtUtc = now,
            PaidAtUtc = now,
            RecordedByUserId = staffUserId
        };
        db.ClientSubscriptions.Add(subscription);
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);
        await SubscriptionChain.Recalculate(db, request.UserId, plan.ActivityId, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var paymentDto = (await LoadPayments(db.Payments.Where(p => p.Id == payment.Id), 1, ct)).Single();
        var subscriptionDto = (await LoadSubscriptions(db.ClientSubscriptions.Where(cs => cs.Id == subscription.Id), ct)).Single();
        int? change = request.Method == PaymentMethods.Cash && request.CashReceivedCents is { } cash
            ? cash - plan.PriceCents
            : null;

        return BillingResult<DeskSaleResponse>.Ok(new DeskSaleResponse(paymentDto, subscriptionDto, change));
    }

    // ───────────────────────────── Caisse du jour ─────────────────────────────

    public async Task<DailySummaryDto> GetDailySummary(DateOnly date, CancellationToken ct)
    {
        var localStart = date.ToDateTime(TimeOnly.MinValue);
        var startUtc = new DateTimeOffset(localStart, Brussels.GetUtcOffset(localStart)).ToUniversalTime();
        var localEnd = date.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var endUtc = new DateTimeOffset(localEnd, Brussels.GetUtcOffset(localEnd)).ToUniversalTime();

        var payments = await LoadPayments(
            db.Payments.Where(p => p.Status == PaymentStatuses.Paid && p.PaidAtUtc >= startUtc && p.PaidAtUtc < endUtc),
            take: 500, ct);

        var byMethod = payments
            .GroupBy(p => p.Method)
            .Select(group => new SummaryLineDto(group.Key, group.Count(), group.Sum(p => p.AmountCents)))
            .OrderByDescending(line => line.TotalCents)
            .ToList();
        var byStaff = payments
            .GroupBy(p => p.RecordedByName ?? "En ligne (client)")
            .Select(group => new SummaryLineDto(group.Key, group.Count(), group.Sum(p => p.AmountCents)))
            .OrderByDescending(line => line.TotalCents)
            .ToList();

        return new DailySummaryDto(date, payments.Count, payments.Sum(p => p.AmountCents), byMethod, byStaff, payments);
    }

    // ───────────────────────────── Règles internes ─────────────────────────────

    /// <summary>
    /// Nouvel abonnement. S’il est acheté par anticipation (<paramref name="previousSubscriptionId"/>),
    /// ses dates provisoires sont aussitôt recalculées par <see cref="SubscriptionChain"/>.
    /// En prévente (activité pas encore lancée), il commence le jour du lancement.
    /// </summary>
    private static ClientSubscription NewSubscription(
        string userId, SubscriptionPlan plan, DateTimeOffset now, int? previousSubscriptionId)
    {
        var start = previousSubscriptionId is null && ActivityLaunch.Pending(plan, ActivityLaunch.Today(now)) is DateOnly launch
            ? ActivityLaunch.StartUtc(launch)
            : now;
        return new()
        {
            UserId = userId,
            SubscriptionPlanId = plan.Id,
            PurchasedAtUtc = now,
            StartsAtUtc = start,
            ExpiresAtUtc = start.AddDays(plan.ValidityDays),
            CreditsRemaining = plan.CreditsGranted,
            Status = SubscriptionStatuses.Active,
            PreviousSubscriptionId = previousSubscriptionId
        };
    }

    /// <summary>
    /// Règle un paiement en ligne/QR : crée l’abonnement puis passe le paiement à « Paid »,
    /// le tout dans une transaction. La mise à jour conditionnelle (Status = Pending) garantit
    /// qu’un même paiement n’active jamais deux abonnements, même en cas d’appels simultanés.
    /// </summary>
    private async Task SettleProviderPayment(int paymentId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var payment = await db.Payments.AsNoTracking()
            .Include(p => p.SubscriptionPlan!).ThenInclude(plan => plan.Activity)
            .Include(p => p.SubscriptionPlan!).ThenInclude(plan => plan!.SecondaryActivity)
            .SingleAsync(p => p.Id == paymentId, ct);
        if (payment.SubscriptionPlan is null || payment.UserId is null) return;

        await LockClient(payment.UserId, ct);

        var now = DateTimeOffset.UtcNow;
        var plan = payment.SubscriptionPlan;
        var decision = await SubscriptionChain.CheckPurchase(db, payment.UserId, plan, ct);
        if (!decision.Allowed)
        {
            // Le client a été servi entre-temps (par ex. à l’accueil). Avec un vrai prestataire,
            // on annulerait ici l’autorisation de paiement ; en démonstration, aucun argent n’a bougé.
            await db.Payments
                .Where(p => p.Id == paymentId && p.Status == PaymentStatuses.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.Status, PaymentStatuses.Failed)
                    .SetProperty(p => p.FailureReason, decision.Message), ct);
            await transaction.CommitAsync(ct);
            return;
        }

        var subscription = NewSubscription(payment.UserId, plan, now, decision.PreviousSubscriptionId);
        db.ClientSubscriptions.Add(subscription);
        await db.SaveChangesAsync(ct);
        await SubscriptionChain.Recalculate(db, payment.UserId, plan.ActivityId, ct);
        await db.SaveChangesAsync(ct);

        var updated = await db.Payments
            .Where(p => p.Id == paymentId && p.Status == PaymentStatuses.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.Status, PaymentStatuses.Paid)
                .SetProperty(p => p.PaidAtUtc, now)
                .SetProperty(p => p.ClientSubscriptionId, subscription.Id), ct);

        if (updated == 0)
        {
            // Déjà réglé par un appel concurrent : on annule l’abonnement créé ici.
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return;
        }

        await transaction.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }

    /// <summary>
    /// Règle le paiement en ligne des invités : le paiement passe à « Paid » et la réservation,
    /// gardée jusque-là, est confirmée, dans une transaction. Les mises à jour conditionnelles
    /// garantissent qu’un paiement expiré ou une réservation annulée entre-temps n’est jamais confirmé.
    /// </summary>
    private async Task SettleReservationPayment(int paymentId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        int? reservationId;
        await using (var transaction = await db.Database.BeginTransactionAsync(ct))
        {
            var paid = await db.Payments
                .Where(p => p.Id == paymentId && p.Status == PaymentStatuses.Pending && p.ExpiresAtUtc > now)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.Status, PaymentStatuses.Paid)
                    .SetProperty(p => p.PaidAtUtc, now), ct);
            if (paid == 0) return;

            reservationId = await db.Payments.Where(p => p.Id == paymentId).Select(p => p.ReservationId).SingleAsync(ct);
            var confirmed = await db.Reservations
                .Where(r => r.Id == reservationId
                    && r.Status == ReservationStatuses.PendingPayment
                    && r.CancelledAtUtc == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(r => r.Status, ReservationStatuses.Confirmed), ct);
            if (confirmed == 0)
            {
                // La réservation a été annulée entre-temps : rien n’est encaissé.
                await transaction.RollbackAsync(ct);
                await db.Payments
                    .Where(p => p.Id == paymentId && p.Status == PaymentStatuses.Pending)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(p => p.Status, PaymentStatuses.Failed)
                        .SetProperty(p => p.FailureReason, "La réservation n’est plus disponible."), ct);
                return;
            }

            await transaction.CommitAsync(ct);
        }

        db.ChangeTracker.Clear();
        await NotifyReservationConfirmed(reservationId!.Value, ct);
    }

    /// <summary>Paiement des invités refusé, expiré ou annulé : la réservation gardée est libérée.</summary>
    private async Task ReleaseIfUnpaid(Payment payment, CancellationToken ct)
    {
        if (payment.ReservationId is int reservationId
            && payment.Status is not (PaymentStatuses.Pending or PaymentStatuses.Paid))
        {
            await PendingInvitations.Release(db, ct, reservationId: reservationId);
        }
    }

    private async Task NotifyReservationConfirmed(int reservationId, CancellationToken ct)
    {
        try
        {
            var reservation = await db.Reservations
                .AsNoTracking()
                .Where(r => r.Id == reservationId)
                .Select(r => new
                {
                    r.UserId,
                    Email = r.User != null ? r.User.Email : null,
                    FirstName = r.User != null ? r.User.FirstName : null,
                    ActivityName = r.Session.Activity.Name,
                    r.Session.StartsAtUtc,
                    r.Session.DurationMinutes,
                    r.PartySize,
                    r.InvitedCount,
                    WithoutSubscription = r.ClientSubscriptionId == null
                })
                .SingleAsync(ct);

            var paid = reservation.WithoutSubscription
                ? (reservation.PartySize == 1 ? "de votre séance" : $"de vos {reservation.PartySize} places")
                : reservation.InvitedCount == 1 ? "de votre invité" : $"de vos {reservation.InvitedCount} invités";
            var placesLabel = reservation.PartySize == 1 ? "1 place" : $"{reservation.PartySize} places";
            if (reservation.UserId is not null)
            {
                await notifications.CreateAsync(
                    reservation.UserId,
                    "Réservation confirmée",
                    $"Le paiement {paid} est reçu : votre réservation pour {reservation.ActivityName} est confirmée ({placesLabel}).",
                    ct);
            }

            if (!string.IsNullOrWhiteSpace(reservation.Email) && !string.IsNullOrWhiteSpace(reservation.FirstName))
            {
                await emailService.SendReservationConfirmationAsync(new ReservationEmailDetails(
                    reservation.Email,
                    reservation.FirstName,
                    reservation.ActivityName,
                    reservation.StartsAtUtc,
                    reservation.DurationMinutes,
                    reservation.PartySize,
                    reservation.WithoutSubscription
                        ? "Paiement en ligne · séance à l’unité"
                        : "Abonnement + paiement en ligne des invités",
                    "Payé"), ct);
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to notify the confirmation of reservation {ReservationId}.", reservationId);
        }
    }

    /// <summary>Sérialise les achats d’un même client (verrou PostgreSQL relâché à la fin de la transaction).</summary>
    private Task LockClient(string userId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({userId}))", ct);

    /// <summary>Annule les paiements en attente des formules qui partagent une activité avec celle-ci.</summary>
    private async Task CancelPendingForActivity(string userId, SubscriptionPlan bought, string reason, CancellationToken ct)
    {
        var activities = SubscriptionChain.ActivitiesOf(bought).ToList();
        var planIds = db.SubscriptionPlans
            .Where(plan => activities.Contains(plan.ActivityId)
                || (plan.SecondaryActivityId != null && activities.Contains(plan.SecondaryActivityId.Value)))
            .Select(plan => (int?)plan.Id);
        await db.Payments
            .Where(p => p.UserId == userId
                && p.Status == PaymentStatuses.Pending
                && planIds.Contains(p.SubscriptionPlanId))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.Status, PaymentStatuses.Cancelled)
                .SetProperty(p => p.FailureReason, reason), ct);
    }

    private async Task ExpireIfStale(Payment payment, CancellationToken ct)
    {
        if (payment.Status != PaymentStatuses.Pending || payment.ExpiresAtUtc is null || payment.ExpiresAtUtc > DateTimeOffset.UtcNow)
            return;
        payment.Status = PaymentStatuses.Expired;
        payment.FailureReason = "La page de paiement a expiré.";
        await db.SaveChangesAsync(ct);
    }

    private async Task ExpireStalePayments(string userId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        await db.Payments
            .Where(p => p.UserId == userId && p.Status == PaymentStatuses.Pending && p.ExpiresAtUtc <= now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.Status, PaymentStatuses.Expired)
                .SetProperty(p => p.FailureReason, "La page de paiement a expiré."), ct);
    }

    private string CheckoutUrl(string sessionId) => $"{options.Value.PublicAppUrl.TrimEnd('/')}/paiement/{sessionId}";

    private static string Initial(string lastName) => string.IsNullOrWhiteSpace(lastName) ? "" : $"{char.ToUpperInvariant(lastName.Trim()[0])}.";

    private async Task<PaymentStatusDto?> BuildStatus(int paymentId, CancellationToken ct)
    {
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null) return null;

        SubscriptionDto? subscription = null;
        if (payment.ClientSubscriptionId is { } subscriptionId)
            subscription = (await LoadSubscriptions(db.ClientSubscriptions.Where(cs => cs.Id == subscriptionId), ct)).SingleOrDefault();

        return new PaymentStatusDto(payment.Id, payment.Status, payment.Method, payment.AmountCents,
            payment.PaidAtUtc, payment.FailureReason, subscription);
    }

    private static async Task<List<SubscriptionDto>> LoadSubscriptions(IQueryable<ClientSubscription> query, CancellationToken ct) =>
        (await LoadSubscriptionsWithOwner(query, ct)).Select(entry => entry.Subscription).ToList();

    private static async Task<List<(string UserId, SubscriptionDto Subscription)>> LoadSubscriptionsWithOwner(
        IQueryable<ClientSubscription> query, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var rows = await query
            .OrderByDescending(cs => cs.PurchasedAtUtc)
            .Select(cs => new
            {
                cs.Id,
                cs.UserId,
                cs.SubscriptionPlanId,
                PlanName = cs.SubscriptionPlan.Name,
                cs.SubscriptionPlan.ActivityId,
                cs.SubscriptionPlan.SecondaryActivityId,
                ActivityName = cs.SubscriptionPlan.Activity.Name,
                SecondaryActivityName = cs.SubscriptionPlan.SecondaryActivity != null ? cs.SubscriptionPlan.SecondaryActivity.Name : null,
                CreditsGranted = cs.SubscriptionPlan.CreditsGranted + cs.Adjustments
                    .Where(a => a.Kind == AdjustmentKinds.Credits && a.Reason != AdjustmentReasons.ReservationCancelled)
                    .Sum(a => a.CreditsDelta),
                cs.CreditsRemaining,
                cs.StartsAtUtc,
                cs.ExpiresAtUtc,
                cs.PreviousSubscriptionId,
                CreditsUsed = cs.Reservations
                    .Where(r => (r.CancelledAtUtc == null && r.Session.StartsAtUtc <= now)
                        || r.Status == ReservationStatuses.LateCancelled)
                    .Sum(r => (int?)(r.PartySize - r.InvitedCount)) ?? 0,
                CreditsReserved = cs.Reservations
                    .Where(r => r.CancelledAtUtc == null && r.Session.StartsAtUtc > now)
                    .Sum(r => (int?)(r.PartySize - r.InvitedCount)) ?? 0,
                // Pour un combiné : séances par activité.
                Usage = cs.Reservations
                    .Where(r => r.CancelledAtUtc == null || r.Status == ReservationStatuses.LateCancelled)
                    .Select(r => new
                    {
                        r.Session.ActivityId,
                        PartySize = r.PartySize - r.InvitedCount,
                        Used = r.Session.StartsAtUtc <= now || r.Status == ReservationStatuses.LateCancelled
                    })
                    .ToList(),
                Payment = cs.Payments
                    .Where(p => p.Status == PaymentStatuses.Paid)
                    .Select(p => new { p.AmountCents, p.PaidAtUtc, p.Method })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        List<ActivityCreditsDto>? PartsOf(
            int activityId, string activityName, int? secondaryId, string? secondaryName, int granted,
            IEnumerable<(int ActivityId, int PartySize, bool Used)> usage)
        {
            if (secondaryId is null || secondaryName is null) return null;
            var credits = SubscriptionChain.CreditsByActivity(activityId, secondaryId, granted);
            var items = usage.ToList();
            return [Part(activityId, activityName), Part(secondaryId.Value, secondaryName)];

            ActivityCreditsDto Part(int id, string name)
            {
                var used = items.Where(item => item.ActivityId == id && item.Used).Sum(item => item.PartySize);
                var reserved = items.Where(item => item.ActivityId == id && !item.Used).Sum(item => item.PartySize);
                return new ActivityCreditsDto(id, name, credits[id], used, reserved, Math.Max(0, credits[id] - used - reserved));
            }
        }

        return rows.Select(row => (row.UserId, new SubscriptionDto(
            row.Id,
            row.SubscriptionPlanId,
            row.PlanName,
            row.ActivityId,
            row.SecondaryActivityName is null ? row.ActivityName : $"{row.ActivityName} + {row.SecondaryActivityName}",
            row.CreditsGranted,
            row.CreditsRemaining,
            row.StartsAtUtc,
            row.ExpiresAtUtc,
            SubscriptionStateOf(row.StartsAtUtc, row.ExpiresAtUtc, row.CreditsRemaining, row.CreditsReserved, now),
            row.Payment?.AmountCents,
            row.Payment?.PaidAtUtc,
            row.Payment?.Method,
            row.CreditsUsed,
            row.CreditsReserved,
            row.PreviousSubscriptionId is not null,
            row.SecondaryActivityId,
            PartsOf(row.ActivityId, row.ActivityName, row.SecondaryActivityId, row.SecondaryActivityName, row.CreditsGranted,
                row.Usage.Select(item => (item.ActivityId, item.PartySize, item.Used)))))).ToList();
    }

    /// <summary>
    /// État affiché. Un abonnement dont tous les crédits sont pris mais qui a encore des séances
    /// réservées à venir reste « Actif » : il ne prend fin qu’à sa dernière séance.
    /// </summary>
    private static string SubscriptionStateOf(
        DateTimeOffset startsAt, DateTimeOffset expiresAt, int creditsRemaining, int creditsReserved, DateTimeOffset now) =>
        expiresAt <= now ? SubscriptionStates.Expired
        : startsAt > now ? SubscriptionStates.Upcoming
        : creditsRemaining <= 0 && creditsReserved <= 0 ? SubscriptionStates.Exhausted
        : SubscriptionStates.Active;

    private static async Task<List<PaymentDto>> LoadPayments(IQueryable<Payment> query, int take, CancellationToken ct)
    {
        return await query
            .OrderByDescending(p => p.PaidAtUtc ?? p.CreatedAtUtc)
            .ThenByDescending(p => p.Id)
            .Take(take)
            .Select(p => new PaymentDto(
                p.Id,
                p.SubscriptionPlan != null
                    ? p.SubscriptionPlan.Name
                    : p.Reservation != null
                        ? (p.Reservation.ClientSubscriptionId != null && p.Reservation.InvitedCount > 0 ? "Invités · séance à l’unité" : "Séance à l’unité")
                        : null,
                p.SubscriptionPlan != null
                    ? (p.SubscriptionPlan.SecondaryActivity != null
                        ? p.SubscriptionPlan.Activity.Name + " + " + p.SubscriptionPlan.SecondaryActivity.Name
                        : p.SubscriptionPlan.Activity.Name)
                    : p.Reservation != null ? p.Reservation.Session.Activity.Name : null,
                p.AmountCents,
                p.Method,
                p.Status,
                p.CreatedAtUtc,
                p.PaidAtUtc,
                p.User != null ? p.User.FirstName + " " + p.User.LastName : null,
                p.RecordedByUser != null ? p.RecordedByUser.FirstName + " " + p.RecordedByUser.LastName : null,
                p.FailureReason))
            .ToListAsync(ct);
    }
}
