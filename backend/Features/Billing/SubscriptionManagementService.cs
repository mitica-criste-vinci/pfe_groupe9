using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public sealed class SubscriptionManagementService(ApplicationDbContext db) : ISubscriptionManagementService
{
    private const int ExpiringSoonDays = 14;

    // ───── Catalogue ─────

    public async Task<IReadOnlyList<ActivityAdminDto>> GetCatalog(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var activities = await db.Activities.OrderBy(a => a.Id).Select(a => new { a.Id, a.Name, a.IsActive }).ToListAsync(ct);
        var plans = await db.SubscriptionPlans
            .OrderBy(p => p.CreditsGranted).ThenBy(p => p.ValidityDays).ThenBy(p => p.Id)
            .Select(p => new PlanAdminDto(
                p.Id, p.ActivityId, p.Name, p.CreditsGranted, p.ValidityDays, p.PriceCents, p.IsActive,
                p.ClientSubscriptions.Count(),
                p.ClientSubscriptions.Count(cs => cs.ExpiresAtUtc > now && cs.CreditsRemaining > 0),
                p.SecondaryActivityId))
            .ToListAsync(ct);

        return activities
            .Select(a => new ActivityAdminDto(a.Id, a.Name, a.IsActive, plans.Where(p => p.ActivityId == a.Id).ToList()))
            .ToList();
    }

    public async Task<BillingResult<ActivityAdminDto>> CreateActivity(ActivityRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (await db.Activities.AnyAsync(a => a.Name.ToLower() == name.ToLower(), ct))
            return BillingResult<ActivityAdminDto>.Fail(BillingErrorCode.Conflict, $"L’activité « {name} » existe déjà.");

        var activity = new Activity { Name = name, IsActive = request.IsActive };
        db.Activities.Add(activity);
        await db.SaveChangesAsync(ct);
        return BillingResult<ActivityAdminDto>.Ok(new ActivityAdminDto(activity.Id, activity.Name, activity.IsActive, []));
    }

    public async Task<BillingResult<ActivityAdminDto>> UpdateActivity(int id, ActivityRequest request, CancellationToken ct)
    {
        var activity = await db.Activities.SingleOrDefaultAsync(a => a.Id == id, ct);
        if (activity is null) return BillingResult<ActivityAdminDto>.Fail(BillingErrorCode.NotFound, "Activité introuvable.");

        var name = request.Name.Trim();
        if (await db.Activities.AnyAsync(a => a.Id != id && a.Name.ToLower() == name.ToLower(), ct))
            return BillingResult<ActivityAdminDto>.Fail(BillingErrorCode.Conflict, $"L’activité « {name} » existe déjà.");

        activity.Name = name;
        activity.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return BillingResult<ActivityAdminDto>.Ok((await GetCatalog(ct)).Single(a => a.Id == id));
    }

    public async Task<BillingResult<PlanAdminDto>> CreatePlan(PlanRequest request, CancellationToken ct)
    {
        if (!await db.Activities.AnyAsync(a => a.Id == request.ActivityId, ct))
            return BillingResult<PlanAdminDto>.Fail(BillingErrorCode.NotFound, "Activité introuvable.");
        if (await ValidateCombo(request, ct) is { } comboError)
            return BillingResult<PlanAdminDto>.Fail(BillingErrorCode.Invalid, comboError);

        var plan = new SubscriptionPlan
        {
            ActivityId = request.ActivityId,
            SecondaryActivityId = request.SecondaryActivityId,
            Name = request.Name.Trim(),
            CreditsGranted = request.CreditsGranted,
            ValidityDays = request.ValidityDays,
            PriceCents = request.PriceCents,
            IsActive = request.IsActive
        };
        db.SubscriptionPlans.Add(plan);
        await db.SaveChangesAsync(ct);
        return BillingResult<PlanAdminDto>.Ok(ToDto(plan, 0, 0));
    }

    /// <summary>
    /// Une formule déjà vendue garde son nombre de séances et sa durée : les modifier changerait
    /// rétroactivement les abonnements en cours. Le nom, le prix (pour les prochaines ventes)
    /// et la disponibilité restent modifiables.
    /// </summary>
    public async Task<BillingResult<PlanAdminDto>> UpdatePlan(int id, PlanRequest request, CancellationToken ct)
    {
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (plan is null) return BillingResult<PlanAdminDto>.Fail(BillingErrorCode.NotFound, "Formule introuvable.");

        var sold = await db.ClientSubscriptions.CountAsync(cs => cs.SubscriptionPlanId == id, ct);
        if (sold > 0 && (plan.CreditsGranted != request.CreditsGranted || plan.ValidityDays != request.ValidityDays
                || plan.SecondaryActivityId != request.SecondaryActivityId))
            return BillingResult<PlanAdminDto>.Fail(BillingErrorCode.Conflict,
                $"Cette formule a déjà été vendue {sold} fois : son nombre de séances, sa durée et ses activités ne peuvent plus changer. " +
                "Créez une nouvelle formule puis retirez celle-ci.");
        if (await ValidateCombo(request, ct) is { } comboError)
            return BillingResult<PlanAdminDto>.Fail(BillingErrorCode.Invalid, comboError);

        plan.SecondaryActivityId = request.SecondaryActivityId;
        plan.Name = request.Name.Trim();
        plan.CreditsGranted = request.CreditsGranted;
        plan.ValidityDays = request.ValidityDays;
        plan.PriceCents = request.PriceCents;
        plan.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);

        return BillingResult<PlanAdminDto>.Ok((await GetCatalog(ct)).SelectMany(a => a.Plans).Single(p => p.Id == id));
    }

    public async Task<BillingResult<PlanRemovalDto>> RemovePlan(int id, CancellationToken ct)
    {
        var plan = await db.SubscriptionPlans.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (plan is null) return BillingResult<PlanRemovalDto>.Fail(BillingErrorCode.NotFound, "Formule introuvable.");

        var used = await db.ClientSubscriptions.AnyAsync(cs => cs.SubscriptionPlanId == id, ct)
                   || await db.Payments.AnyAsync(p => p.SubscriptionPlanId == id, ct);
        if (used)
        {
            // Déjà vendue : on la retire de la vente mais on garde l’historique des clients.
            plan.IsActive = false;
            await db.SaveChangesAsync(ct);
            return BillingResult<PlanRemovalDto>.Ok(new PlanRemovalDto(id, "Archived",
                "Formule retirée de la vente. Elle reste visible dans l’historique des clients qui l’ont achetée."));
        }

        db.SubscriptionPlans.Remove(plan);
        await db.SaveChangesAsync(ct);
        return BillingResult<PlanRemovalDto>.Ok(new PlanRemovalDto(id, "Deleted", "Formule supprimée."));
    }

    private static PlanAdminDto ToDto(SubscriptionPlan plan, int sold, int active) =>
        new(plan.Id, plan.ActivityId, plan.Name, plan.CreditsGranted, plan.ValidityDays, plan.PriceCents, plan.IsActive, sold, active,
            plan.SecondaryActivityId);

    /// <summary>Formule combinée : deux activités différentes, séances partagées moitié-moitié.</summary>
    private async Task<string?> ValidateCombo(PlanRequest request, CancellationToken ct)
    {
        if (request.SecondaryActivityId is not int secondary) return null;
        if (secondary == request.ActivityId)
            return "Une formule combinée associe deux activités différentes.";
        if (!await db.Activities.AnyAsync(a => a.Id == secondary, ct))
            return "Seconde activité introuvable.";
        if (request.CreditsGranted % 2 != 0)
            return "Une formule combinée partage ses séances moitié-moitié : choisissez un nombre de séances pair.";
        return null;
    }

    // ───── Tableau de bord ─────

    public async Task<SubscriptionBoardDto> GetBoard(string? filter, int? activityId, string? search, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var soon = now.AddDays(ExpiringSoonDays);

        var scope = db.ClientSubscriptions.AsQueryable();
        if (activityId is not null)
            scope = scope.Where(cs => cs.SubscriptionPlan.ActivityId == activityId || cs.SubscriptionPlan.SecondaryActivityId == activityId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var escaped = search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = $"%{escaped}%";
            scope = scope.Where(cs => EF.Functions.ILike(cs.User.FirstName, pattern)
                || EF.Functions.ILike(cs.User.LastName, pattern)
                || EF.Functions.ILike(cs.User.Email!, pattern)
                || EF.Functions.ILike(cs.User.FirstName + " " + cs.User.LastName, pattern)
                || EF.Functions.ILike(cs.User.LastName + " " + cs.User.FirstName, pattern));
        }

        IQueryable<ClientSubscription> Active(IQueryable<ClientSubscription> q) => q.Where(cs => cs.ExpiresAtUtc > now && cs.CreditsRemaining > 0);
        IQueryable<ClientSubscription> Expiring(IQueryable<ClientSubscription> q) => Active(q).Where(cs => cs.ExpiresAtUtc <= soon);
        IQueryable<ClientSubscription> LastCredit(IQueryable<ClientSubscription> q) => Active(q).Where(cs => cs.CreditsRemaining == 1 && cs.SubscriptionPlan.CreditsGranted > 1);
        IQueryable<ClientSubscription> Exhausted(IQueryable<ClientSubscription> q) => q.Where(cs => cs.ExpiresAtUtc > now && cs.CreditsRemaining <= 0);
        IQueryable<ClientSubscription> Expired(IQueryable<ClientSubscription> q) => q.Where(cs => cs.ExpiresAtUtc <= now);

        var counts = new SubscriptionCountsDto(
            await Active(scope).CountAsync(ct),
            await Expiring(scope).CountAsync(ct),
            await LastCredit(scope).CountAsync(ct),
            await Exhausted(scope).CountAsync(ct),
            await Expired(scope).CountAsync(ct),
            await scope.CountAsync(ct));

        var filtered = filter switch
        {
            "active" => Active(scope),
            "expiring" => Expiring(scope),
            "lastCredit" => LastCredit(scope),
            "exhausted" => Exhausted(scope),
            "expired" => Expired(scope),
            _ => scope
        };
        filtered = filter is "expiring" or "active" or "lastCredit"
            ? filtered.OrderBy(cs => cs.ExpiresAtUtc)
            : filtered.OrderByDescending(cs => cs.ExpiresAtUtc);

        var items = await ProjectRows(filtered.Take(300), now).ToListAsync(ct);
        return new SubscriptionBoardDto(counts, items);
    }

    private IQueryable<SubscriptionRowDto> ProjectRows(IQueryable<ClientSubscription> query, DateTimeOffset now)
    {
        return query
            .Select(cs => new
            {
                Subscription = cs,
                Total = cs.SubscriptionPlan.CreditsGranted
                    + cs.Adjustments
                        .Where(a => a.Kind == AdjustmentKinds.Credits && a.Reason != AdjustmentReasons.ReservationCancelled)
                        .Sum(a => a.CreditsDelta)
            })
            .Select(x => new SubscriptionRowDto(
                x.Subscription.Id,
                x.Subscription.UserId,
                x.Subscription.User.FirstName + " " + x.Subscription.User.LastName,
                x.Subscription.User.Email ?? "",
                x.Subscription.SubscriptionPlan.ActivityId,
                x.Subscription.SubscriptionPlan.SecondaryActivity != null
                    ? x.Subscription.SubscriptionPlan.Activity.Name + " + " + x.Subscription.SubscriptionPlan.SecondaryActivity.Name
                    : x.Subscription.SubscriptionPlan.Activity.Name,
                x.Subscription.SubscriptionPlan.Name,
                x.Subscription.CreditsRemaining,
                x.Total,
                x.Subscription.StartsAtUtc,
                x.Subscription.ExpiresAtUtc,
                x.Subscription.ExpiresAtUtc <= now ? SubscriptionStates.Expired
                    : x.Subscription.StartsAtUtc > now ? SubscriptionStates.Upcoming
                    : x.Subscription.CreditsRemaining <= 0 ? SubscriptionStates.Exhausted
                    : SubscriptionStates.Active,
                // « Renouvelé » : le client a déjà racheté une formule qui couvre une de ces activités
                // (le même type, ou un combiné / un abonnement simple pris à la suite), inutile de le relancer.
                db.ClientSubscriptions.Any(other => other.UserId == x.Subscription.UserId
                    && other.Id != x.Subscription.Id
                    && other.PurchasedAtUtc > x.Subscription.PurchasedAtUtc
                    && (other.SubscriptionPlan.ActivityId == x.Subscription.SubscriptionPlan.ActivityId
                        || other.SubscriptionPlan.ActivityId == x.Subscription.SubscriptionPlan.SecondaryActivityId
                        || other.SubscriptionPlan.SecondaryActivityId == x.Subscription.SubscriptionPlan.ActivityId
                        || (other.SubscriptionPlan.SecondaryActivityId != null
                            && other.SubscriptionPlan.SecondaryActivityId == x.Subscription.SubscriptionPlan.SecondaryActivityId))),
                x.Subscription.Payments.Where(p => p.Status == PaymentStatuses.Paid).Select(p => (int?)p.AmountCents).FirstOrDefault(),
                x.Subscription.Payments.Where(p => p.Status == PaymentStatuses.Paid).Select(p => p.Method).FirstOrDefault(),
                x.Subscription.Adjustments.Count()));
    }

    // ───── Ajustement des crédits ─────

    public async Task<BillingResult<SubscriptionRowDto>> AdjustCredits(
        int subscriptionId, AdjustCreditsRequest request, string staffUserId, CancellationToken ct)
    {
        if (request.Delta == 0)
            return BillingResult<SubscriptionRowDto>.Fail(BillingErrorCode.Invalid, "Indiquez un nombre de séances à ajouter ou à retirer.");
        if (!AdjustmentReasons.IsManual(request.Reason))
            return BillingResult<SubscriptionRowDto>.Fail(BillingErrorCode.Invalid, "Choisissez un motif.");
        if (request.Reason == AdjustmentReasons.Other && string.IsNullOrWhiteSpace(request.Comment))
            return BillingResult<SubscriptionRowDto>.Fail(BillingErrorCode.Invalid, "Précisez le motif dans le commentaire.");

        var subscription = await db.ClientSubscriptions.SingleOrDefaultAsync(cs => cs.Id == subscriptionId, ct);
        if (subscription is null)
            return BillingResult<SubscriptionRowDto>.Fail(BillingErrorCode.NotFound, "Abonnement introuvable.");

        var before = subscription.CreditsRemaining;
        if (before + request.Delta < 0)
            return BillingResult<SubscriptionRowDto>.Fail(BillingErrorCode.Invalid,
                $"Impossible de retirer {-request.Delta} séance(s) : il n’en reste que {before}.");

        subscription.CreditsRemaining = before + request.Delta;
        SubscriptionJournal.Record(db, subscription, AdjustmentKinds.Credits, before, subscription.ExpiresAtUtc,
            request.Reason, request.Comment, staffUserId);
        await db.SaveChangesAsync(ct);
        // Un crédit ajouté ou retiré peut avancer ou reculer le début de l’abonnement suivant.
        await SubscriptionChain.Recalculate(db, subscriptionId, ct);
        await db.SaveChangesAsync(ct);

        var row = await ProjectRows(db.ClientSubscriptions.Where(cs => cs.Id == subscriptionId), DateTimeOffset.UtcNow).SingleAsync(ct);
        return BillingResult<SubscriptionRowDto>.Ok(row);
    }

    // ───── Journal ─────

    public async Task<IReadOnlyList<AdjustmentDto>> GetJournal(int? subscriptionId, string? userId, int take, CancellationToken ct)
    {
        var query = db.SubscriptionAdjustments.AsQueryable();
        if (subscriptionId is not null) query = query.Where(a => a.ClientSubscriptionId == subscriptionId);
        if (!string.IsNullOrWhiteSpace(userId)) query = query.Where(a => a.ClientSubscription.UserId == userId);

        return await query
            .OrderByDescending(a => a.CreatedAtUtc).ThenByDescending(a => a.Id)
            .Take(Math.Clamp(take, 1, 500))
            .Select(a => new AdjustmentDto(
                a.Id,
                a.ClientSubscriptionId,
                a.ClientSubscription.UserId,
                a.ClientSubscription.User.FirstName + " " + a.ClientSubscription.User.LastName,
                a.ClientSubscription.SubscriptionPlan.SecondaryActivity != null
                    ? a.ClientSubscription.SubscriptionPlan.Activity.Name + " + " + a.ClientSubscription.SubscriptionPlan.SecondaryActivity.Name
                    : a.ClientSubscription.SubscriptionPlan.Activity.Name,
                a.ClientSubscription.SubscriptionPlan.Name,
                a.Kind,
                a.CreditsDelta,
                a.DaysDelta,
                a.CreditsBefore,
                a.CreditsAfter,
                a.ExpiresBeforeUtc,
                a.ExpiresAfterUtc,
                a.Reason,
                a.Comment,
                a.PerformedByUser != null ? a.PerformedByUser.FirstName + " " + a.PerformedByUser.LastName : null,
                a.CreatedAtUtc))
            .ToListAsync(ct);
    }
}
