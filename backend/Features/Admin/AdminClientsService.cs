using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public class AdminClientsService(ApplicationDbContext db) : IAdminClientsService
{
    public async Task<IReadOnlyList<ClientSummaryResponse>> SearchClients(string search, CancellationToken ct)
    {
        var clients = db.Users
            .Where(u => u.IsActive
                && db.UserRoles.Any(ur => ur.UserId == u.Id
                    && db.Roles.Any(role => role.Id == ur.RoleId && role.Name == "Client")));

        var term = search.Trim();
        if (term.Length > 0)
        {
            var escaped = term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = $"%{escaped}%";
            clients = clients.Where(u =>
                EF.Functions.ILike(u.FirstName, pattern)
                || EF.Functions.ILike(u.LastName, pattern)
                || EF.Functions.ILike(u.Email!, pattern)
                || EF.Functions.ILike(u.FirstName + " " + u.LastName, pattern));
        }

        return await clients
            .OrderBy(u => u.LastName).ThenBy(u => u.FirstName)
            .Take(20)
            .Select(u => new ClientSummaryResponse(u.Id, u.FirstName, u.LastName, u.Email ?? ""))
            .ToListAsync(ct);
    }

    public async Task<ClientDetailResponse?> GetClient(string userId, CancellationToken ct)
    {
        var user = await db.Users
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => new { u.Id, u.FirstName, u.LastName, Email = u.Email ?? "", u.PhoneNumber })
            .SingleOrDefaultAsync(ct);
        if (user is null) return null;

        var subscriptions = await db.ClientSubscriptions
            .Where(cs => cs.UserId == userId)
            .OrderByDescending(cs => cs.ExpiresAtUtc).ThenByDescending(cs => cs.Id)
            .Select(cs => new ClientSubscriptionResponse(
                cs.Id,
                cs.SubscriptionPlan.Name,
                cs.SubscriptionPlan.SecondaryActivity != null
                    ? cs.SubscriptionPlan.Activity.Name + " + " + cs.SubscriptionPlan.SecondaryActivity.Name
                    : cs.SubscriptionPlan.Activity.Name,
                cs.PurchasedAtUtc,
                cs.StartsAtUtc,
                cs.ExpiresAtUtc,
                cs.CreditsRemaining,
                cs.SubscriptionPlan.CreditsGranted + cs.Adjustments
                    .Where(a => a.Kind == AdjustmentKinds.Credits && a.Reason != AdjustmentReasons.ReservationCancelled)
                    .Sum(a => a.CreditsDelta)))
            .ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;
        var upcoming = await db.Reservations
            .Where(r => r.UserId == userId && r.CancelledAtUtc == null && r.Session.StartsAtUtc >= now)
            .OrderBy(r => r.Session.StartsAtUtc).ThenBy(r => r.Id)
            .Select(r => new ClientReservationResponse(
                r.Id, r.SessionId, r.Session.Activity.Name, r.Session.StartsAtUtc))
            .ToListAsync(ct);

        return new ClientDetailResponse(
            user.Id, user.FirstName, user.LastName, user.Email, user.PhoneNumber, subscriptions, upcoming);
    }

    public async Task<ExtendSubscriptionResponse?> ExtendSubscription(
        int subscriptionId, ExtendSubscriptionRequest request, string managerId, CancellationToken ct)
    {
        var subscription = await db.ClientSubscriptions
            .SingleOrDefaultAsync(cs => cs.Id == subscriptionId, ct);
        if (subscription is null) return null;

        var expiresBefore = subscription.ExpiresAtUtc;
        subscription.ExpiresAtUtc = subscription.ExpiresAtUtc.AddDays(request.Days);
        SubscriptionJournal.Record(db, subscription, AdjustmentKinds.Extension, subscription.CreditsRemaining, expiresBefore,
            AdjustmentReasons.IsManual(request.Reason) ? request.Reason! : AdjustmentReasons.Correction, request.Comment, managerId);
        await db.SaveChangesAsync(ct);
        await SubscriptionChain.Recalculate(db, subscription.Id, ct);
        await db.SaveChangesAsync(ct);
        return new ExtendSubscriptionResponse(subscription.Id, subscription.ExpiresAtUtc);
    }
}
