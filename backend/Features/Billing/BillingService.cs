using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Kineline.Api.Billing;

public interface IBillingService
{
    Task<IReadOnlyList<PlanDto>> GetPlans(int? activityId, CancellationToken ct);
    Task<ClientBillingOverview?> GetClientOverview(string userId, CancellationToken ct);
    Task<IReadOnlyList<DeskClientDto>> SearchClients(string search, CancellationToken ct);

    Task<BillingResult<CheckoutStartedDto>> StartCheckout(
        string userId, int planId, string method, string? recordedByUserId, CancellationToken ct);
    Task<CheckoutInfoDto?> GetCheckout(string sessionId, CancellationToken ct);
    Task<BillingResult<PaymentStatusDto>> CompleteCheckout(
        string sessionId, bool succeeded, string? instrument, CancellationToken ct);
    Task<BillingResult<PaymentStatusDto>> GetPaymentStatus(
        int paymentId, string requesterId, bool requesterIsStaff, CancellationToken ct);
    Task<BillingResult<PaymentStatusDto>> CancelPending(int paymentId, CancellationToken ct);

    Task<BillingResult<DeskSaleResponse>> SellAtDesk(
        string staffUserId, DeskSaleRequest request, CancellationToken ct);
    Task<DailySummaryDto> GetDailySummary(DateOnly date, CancellationToken ct);
}

/// <summary>
/// Abonnements et paiements. Une seule règle d’activation pour tous les canaux :
/// un paiement réglé crée immédiatement un abonnement actif, dans la même transaction.
/// Il ne peut donc exister ni paiement réglé sans abonnement, ni abonnement sans paiement.
/// </summary>
public sealed class BillingService(
    ApplicationDbContext db,
    IPaymentProvider provider,
    IOptions<PaymentOptions> options,
    ILogger<BillingService> logger) : IBillingService
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    // ───────────────────────────── Catalogue ─────────────────────────────

    public async Task<IReadOnlyList<PlanDto>> GetPlans(int? activityId, CancellationToken ct)
    {
        return await db.SubscriptionPlans
            .Where(plan => plan.IsActive && plan.Activity.IsActive
                && (activityId == null || plan.ActivityId == activityId))
            .OrderBy(plan => plan.ActivityId)
            .ThenBy(plan => plan.CreditsGranted)
            .ThenBy(plan => plan.ValidityDays)
            .Select(plan => new PlanDto(
                plan.Id,
                plan.ActivityId,
                plan.Activity.Name,
                plan.Name,
                plan.CreditsGranted,
                plan.ValidityDays,
                plan.PriceCents,
                plan.CreditsGranted > 0 ? plan.PriceCents / plan.CreditsGranted : plan.PriceCents))
            .ToListAsync(ct);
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

        return new ClientBillingOverview(client, subscriptions, payments);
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

        var plan = await db.SubscriptionPlans.Include(p => p.Activity)
            .SingleOrDefaultAsync(p => p.Id == planId && p.IsActive && p.Activity.IsActive, ct);
        if (plan is null)
            return BillingResult<CheckoutStartedDto>.Fail(BillingErrorCode.NotFound, "Cette formule n’est pas disponible.");

        if (!await db.Users.AnyAsync(user => user.Id == userId && user.IsActive, ct))
            return BillingResult<CheckoutStartedDto>.Fail(BillingErrorCode.NotFound, "Client introuvable.");

        var blocking = await FindBlockingSubscription(userId, plan.ActivityId, ct);
        if (blocking is not null)
            return BillingResult<CheckoutStartedDto>.Fail(BillingErrorCode.Conflict, BlockingMessage(blocking, plan.Activity.Name));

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
        await CancelPendingForActivity(userId, plan.ActivityId, "Remplacé par un nouveau paiement.", ct);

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
        var checkout = provider.CreateCheckout(payment, plan);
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
            .Include(p => p.User)
            .SingleOrDefaultAsync(p => p.ProviderSessionId == sessionId, ct);
        if (payment?.SubscriptionPlan is null || payment.User is null) return null;

        await ExpireIfStale(payment, ct);

        var plan = payment.SubscriptionPlan;
        return new CheckoutInfoDto(
            sessionId,
            payment.Id,
            payment.Status,
            payment.Method,
            payment.AmountCents,
            plan.Name,
            plan.Activity.Name,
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
            if (succeeded)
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
        return BillingResult<PaymentStatusDto>.Ok((await BuildStatus(paymentId, ct))!);
    }

    // ───────────────────────────── Encaissement à l’accueil ─────────────────────────────

    public async Task<BillingResult<DeskSaleResponse>> SellAtDesk(
        string staffUserId, DeskSaleRequest request, CancellationToken ct)
    {
        if (!PaymentMethods.IsDesk(request.Method))
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.Invalid, "Choisissez « Espèces » ou « Carte ».");

        var plan = await db.SubscriptionPlans.Include(p => p.Activity)
            .SingleOrDefaultAsync(p => p.Id == request.PlanId && p.IsActive && p.Activity.IsActive, ct);
        if (plan is null)
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.NotFound, "Cette formule n’est pas disponible.");

        if (request.Method == PaymentMethods.Cash && request.CashReceivedCents is { } received && received < plan.PriceCents)
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.Invalid, "Le montant reçu est inférieur au prix de la formule.");

        if (!await db.Users.AnyAsync(user => user.Id == request.UserId && user.IsActive, ct))
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.NotFound, "Client introuvable.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockClient(request.UserId, ct);

        var blocking = await FindBlockingSubscription(request.UserId, plan.ActivityId, ct);
        if (blocking is not null)
            return BillingResult<DeskSaleResponse>.Fail(BillingErrorCode.Conflict, BlockingMessage(blocking, plan.Activity.Name));

        // Si le client avait commencé à payer en ligne (ou par QR) pour cette activité, on clôture cette tentative.
        await CancelPendingForActivity(request.UserId, plan.ActivityId, "Réglé à l’accueil.", ct);

        var now = DateTimeOffset.UtcNow;
        var subscription = NewSubscription(request.UserId, plan, now);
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
    /// Règle « pas d’achat anticipé » : tant qu’un abonnement de la même activité est valide
    /// (date non dépassée et crédits restants), on ne peut pas en acheter un autre.
    /// </summary>
    private Task<ClientSubscription?> FindBlockingSubscription(string userId, int activityId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        return db.ClientSubscriptions
            .Where(cs => cs.UserId == userId
                && cs.SubscriptionPlan.ActivityId == activityId
                && cs.Status == SubscriptionStatuses.Active
                && cs.ExpiresAtUtc > now
                && cs.CreditsRemaining > 0)
            .OrderBy(cs => cs.ExpiresAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    private static string BlockingMessage(ClientSubscription subscription, string activityName)
    {
        var expires = TimeZoneInfo.ConvertTime(subscription.ExpiresAtUtc, Brussels);
        var credits = subscription.CreditsRemaining == 1 ? "1 séance" : $"{subscription.CreditsRemaining} séances";
        return $"Un abonnement {activityName} est encore valide ({credits} jusqu’au {expires:dd'/'MM'/'yyyy}). " +
               "Un nouvel abonnement pourra être acheté quand il sera épuisé ou expiré.";
    }

    private static ClientSubscription NewSubscription(string userId, SubscriptionPlan plan, DateTimeOffset now) => new()
    {
        UserId = userId,
        SubscriptionPlanId = plan.Id,
        PurchasedAtUtc = now,
        StartsAtUtc = now,
        ExpiresAtUtc = now.AddDays(plan.ValidityDays),
        CreditsRemaining = plan.CreditsGranted,
        Status = SubscriptionStatuses.Active
    };

    /// <summary>
    /// Règle un paiement en ligne/QR : crée l’abonnement puis passe le paiement à « Paid »,
    /// le tout dans une transaction. La mise à jour conditionnelle (Status = Pending) garantit
    /// qu’un même paiement n’active jamais deux abonnements, même en cas d’appels simultanés.
    /// </summary>
    private async Task SettleProviderPayment(int paymentId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var payment = await db.Payments.AsNoTracking()
            .Include(p => p.SubscriptionPlan)
            .SingleAsync(p => p.Id == paymentId, ct);
        if (payment.SubscriptionPlan is null || payment.UserId is null) return;

        await LockClient(payment.UserId, ct);

        var now = DateTimeOffset.UtcNow;
        var blocking = await FindBlockingSubscription(payment.UserId, payment.SubscriptionPlan.ActivityId, ct);
        if (blocking is not null)
        {
            // Le client a été servi entre-temps (par ex. à l’accueil). Avec un vrai prestataire,
            // on annulerait ici l’autorisation de paiement ; en démonstration, aucun argent n’a bougé.
            await db.Payments
                .Where(p => p.Id == paymentId && p.Status == PaymentStatuses.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.Status, PaymentStatuses.Failed)
                    .SetProperty(p => p.FailureReason, "Un abonnement valide existe déjà pour cette activité."), ct);
            await transaction.CommitAsync(ct);
            return;
        }

        var subscription = NewSubscription(payment.UserId, payment.SubscriptionPlan, now);
        db.ClientSubscriptions.Add(subscription);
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

    /// <summary>Sérialise les achats d’un même client (verrou PostgreSQL relâché à la fin de la transaction).</summary>
    private Task LockClient(string userId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtext({userId}))", ct);

    private async Task CancelPendingForActivity(string userId, int activityId, string reason, CancellationToken ct)
    {
        var planIds = db.SubscriptionPlans.Where(plan => plan.ActivityId == activityId).Select(plan => (int?)plan.Id);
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
        var rows = await query
            .OrderByDescending(cs => cs.PurchasedAtUtc)
            .Select(cs => new
            {
                cs.Id,
                cs.UserId,
                cs.SubscriptionPlanId,
                PlanName = cs.SubscriptionPlan.Name,
                cs.SubscriptionPlan.ActivityId,
                ActivityName = cs.SubscriptionPlan.Activity.Name,
                CreditsGranted = cs.SubscriptionPlan.CreditsGranted + cs.Adjustments
                    .Where(a => a.Kind == AdjustmentKinds.Credits && a.Reason != AdjustmentReasons.ReservationCancelled)
                    .Sum(a => a.CreditsDelta),
                cs.CreditsRemaining,
                cs.StartsAtUtc,
                cs.ExpiresAtUtc,
                Payment = cs.Payments
                    .Where(p => p.Status == PaymentStatuses.Paid)
                    .Select(p => new { p.AmountCents, p.PaidAtUtc, p.Method })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;
        return rows.Select(row => (row.UserId, new SubscriptionDto(
            row.Id,
            row.SubscriptionPlanId,
            row.PlanName,
            row.ActivityId,
            row.ActivityName,
            row.CreditsGranted,
            row.CreditsRemaining,
            row.StartsAtUtc,
            row.ExpiresAtUtc,
            row.ExpiresAtUtc <= now ? SubscriptionStates.Expired
                : row.CreditsRemaining <= 0 ? SubscriptionStates.Exhausted
                : SubscriptionStates.Active,
            row.Payment?.AmountCents,
            row.Payment?.PaidAtUtc,
            row.Payment?.Method))).ToList();
    }

    private static async Task<List<PaymentDto>> LoadPayments(IQueryable<Payment> query, int take, CancellationToken ct)
    {
        return await query
            .OrderByDescending(p => p.PaidAtUtc ?? p.CreatedAtUtc)
            .ThenByDescending(p => p.Id)
            .Take(take)
            .Select(p => new PaymentDto(
                p.Id,
                p.SubscriptionPlan != null ? p.SubscriptionPlan.Name : null,
                p.SubscriptionPlan != null ? p.SubscriptionPlan.Activity.Name : null,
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
