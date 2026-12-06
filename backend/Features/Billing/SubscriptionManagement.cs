using System.ComponentModel.DataAnnotations;

using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Billing;

// ───────────────────────────── Journal ─────────────────────────────

public static class AdjustmentKinds
{
    public const string Credits = "Credits";
    public const string Extension = "Extension";
}

public static class AdjustmentReasons
{
    public const string KinelineCancellation = "KinelineCancellation";
    public const string MedicalCertificate = "MedicalCertificate";
    public const string Goodwill = "Goodwill";
    public const string Correction = "Correction";
    public const string Other = "Other";
    /// <summary>Automatique : crédit rendu quand un gestionnaire désinscrit un client d’une séance.</summary>
    public const string ReservationCancelled = "ReservationCancelled";

    /// <summary>Motifs qu’un gestionnaire peut choisir.</summary>
    public static readonly string[] Manual = [KinelineCancellation, MedicalCertificate, Goodwill, Correction, Other];

    public static bool IsManual(string? reason) => reason is not null && Manual.Contains(reason);
}

/// <summary>
/// Écrit dans le journal. Règle du total de séances d’un abonnement :
/// séances de la formule + ajustements manuels de crédits. Les crédits rendus lors d’une
/// désinscription (<see cref="AdjustmentReasons.ReservationCancelled"/>) ne changent pas ce total,
/// ils annulent simplement une consommation.
/// </summary>
public static class SubscriptionJournal
{
    public static void Record(
        ApplicationDbContext db,
        ClientSubscription subscription,
        string kind,
        int creditsBefore,
        DateTimeOffset expiresBefore,
        string reason,
        string? comment,
        string? performedByUserId)
    {
        db.SubscriptionAdjustments.Add(new SubscriptionAdjustment
        {
            ClientSubscription = subscription,
            Kind = kind,
            CreditsBefore = creditsBefore,
            CreditsAfter = subscription.CreditsRemaining,
            CreditsDelta = subscription.CreditsRemaining - creditsBefore,
            ExpiresBeforeUtc = expiresBefore,
            ExpiresAfterUtc = subscription.ExpiresAtUtc,
            DaysDelta = (int)Math.Round((subscription.ExpiresAtUtc - expiresBefore).TotalDays),
            Reason = reason,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            PerformedByUserId = performedByUserId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
    }
}

// ───────────────────────────── DTOs ─────────────────────────────

public sealed record PlanAdminDto(
    int Id, int ActivityId, string Name, int CreditsGranted, int ValidityDays, int PriceCents,
    bool IsActive, int SoldCount, int ActiveCount);

public sealed record ActivityAdminDto(int Id, string Name, bool IsActive, IReadOnlyList<PlanAdminDto> Plans);

public sealed class ActivityRequest
{
    [Required, StringLength(60, MinimumLength = 2)]
    public string Name { get; init; } = "";
    public bool IsActive { get; init; } = true;
}

public sealed class PlanRequest
{
    public int ActivityId { get; init; }
    [Required, StringLength(80, MinimumLength = 2)]
    public string Name { get; init; } = "";
    [Range(1, 200)]
    public int CreditsGranted { get; init; }
    [Range(1, 730)]
    public int ValidityDays { get; init; }
    [Range(100, 1_000_000)]
    public int PriceCents { get; init; }
    public bool IsActive { get; init; } = true;
}

public sealed record PlanRemovalDto(int PlanId, string Outcome, string Message);

public sealed class AdjustCreditsRequest
{
    [Range(-100, 100)]
    public int Delta { get; init; }
    [Required]
    public string Reason { get; init; } = "";
    [StringLength(500)]
    public string? Comment { get; init; }
}

public sealed record SubscriptionRowDto(
    int Id,
    string UserId,
    string ClientName,
    string ClientEmail,
    int ActivityId,
    string ActivityName,
    string PlanName,
    int CreditsRemaining,
    int CreditsTotal,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset ExpiresAtUtc,
    string State,
    bool Renewed,
    int? PaidAmountCents,
    string? PaymentMethod,
    int AdjustmentCount);

public sealed record SubscriptionCountsDto(int Active, int Expiring, int LastCredit, int Exhausted, int Expired, int All);

public sealed record SubscriptionBoardDto(SubscriptionCountsDto Counts, IReadOnlyList<SubscriptionRowDto> Items);

public sealed record AdjustmentDto(
    int Id,
    int SubscriptionId,
    string UserId,
    string ClientName,
    string ActivityName,
    string PlanName,
    string Kind,
    int CreditsDelta,
    int DaysDelta,
    int CreditsBefore,
    int CreditsAfter,
    DateTimeOffset ExpiresBeforeUtc,
    DateTimeOffset ExpiresAfterUtc,
    string Reason,
    string? Comment,
    string? PerformedByName,
    DateTimeOffset CreatedAtUtc);

// ───────────────────────────── Service ─────────────────────────────

public interface ISubscriptionManagementService
{
    Task<IReadOnlyList<ActivityAdminDto>> GetCatalog(CancellationToken ct);
    Task<BillingResult<ActivityAdminDto>> CreateActivity(ActivityRequest request, CancellationToken ct);
    Task<BillingResult<ActivityAdminDto>> UpdateActivity(int id, ActivityRequest request, CancellationToken ct);
    Task<BillingResult<PlanAdminDto>> CreatePlan(PlanRequest request, CancellationToken ct);
    Task<BillingResult<PlanAdminDto>> UpdatePlan(int id, PlanRequest request, CancellationToken ct);
    Task<BillingResult<PlanRemovalDto>> RemovePlan(int id, CancellationToken ct);

    Task<SubscriptionBoardDto> GetBoard(string? filter, int? activityId, string? search, CancellationToken ct);
    Task<BillingResult<SubscriptionRowDto>> AdjustCredits(int subscriptionId, AdjustCreditsRequest request, string staffUserId, CancellationToken ct);
    Task<IReadOnlyList<AdjustmentDto>> GetJournal(int? subscriptionId, string? userId, int take, CancellationToken ct);
}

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
                p.ClientSubscriptions.Count(cs => cs.ExpiresAtUtc > now && cs.CreditsRemaining > 0)))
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

        var plan = new SubscriptionPlan
        {
            ActivityId = request.ActivityId,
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
        if (sold > 0 && (plan.CreditsGranted != request.CreditsGranted || plan.ValidityDays != request.ValidityDays))
            return BillingResult<PlanAdminDto>.Fail(BillingErrorCode.Conflict,
                $"Cette formule a déjà été vendue {sold} fois : son nombre de séances et sa durée ne peuvent plus changer. " +
                "Créez une nouvelle formule puis retirez celle-ci.");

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
        new(plan.Id, plan.ActivityId, plan.Name, plan.CreditsGranted, plan.ValidityDays, plan.PriceCents, plan.IsActive, sold, active);

    // ───── Tableau de bord ─────

    public async Task<SubscriptionBoardDto> GetBoard(string? filter, int? activityId, string? search, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var soon = now.AddDays(ExpiringSoonDays);

        var scope = db.ClientSubscriptions.AsQueryable();
        if (activityId is not null) scope = scope.Where(cs => cs.SubscriptionPlan.ActivityId == activityId);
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
                x.Subscription.SubscriptionPlan.Activity.Name,
                x.Subscription.SubscriptionPlan.Name,
                x.Subscription.CreditsRemaining,
                x.Total,
                x.Subscription.StartsAtUtc,
                x.Subscription.ExpiresAtUtc,
                x.Subscription.ExpiresAtUtc <= now ? SubscriptionStates.Expired
                    : x.Subscription.CreditsRemaining <= 0 ? SubscriptionStates.Exhausted
                    : SubscriptionStates.Active,
                // « Renouvelé » : le client a déjà racheté une formule de cette activité, inutile de le relancer.
                db.ClientSubscriptions.Any(other => other.UserId == x.Subscription.UserId
                    && other.Id != x.Subscription.Id
                    && other.SubscriptionPlan.ActivityId == x.Subscription.SubscriptionPlan.ActivityId
                    && other.PurchasedAtUtc > x.Subscription.PurchasedAtUtc),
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
                a.ClientSubscription.SubscriptionPlan.Activity.Name,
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
