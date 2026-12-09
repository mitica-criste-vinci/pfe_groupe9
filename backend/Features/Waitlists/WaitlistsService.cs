using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Kineline.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.Waitlists;

public sealed class WaitlistsService(ApplicationDbContext db) : IWaitlistsService
{
    public Task<List<WaitlistEntryDto>> GetMine(string userId, CancellationToken ct)
    {
        var cutoff = DateTimeOffset.UtcNow + ReservationsService.BookingCutoff;
        return db.WaitlistEntries.Where(e => e.UserId == userId)
            .OrderByDescending(e => e.Session.StartsAtUtc)
            .Select(e => new WaitlistEntryDto(e.Id, e.SessionId, e.Session.Activity.Name,
                e.Session.StartsAtUtc, e.PartySize, e.PaymentMethod, e.Status,
                e.Status == WaitlistEntryStatus.Canceled && e.Session.StartsAtUtc > cutoff &&
                e.Session.Status == SessionStatus.Scheduled && e.Session.CancellationReason == null &&
                !e.Session.Reservations.Any(r => r.UserId == userId && r.CancelledAtUtc == null)))
            .ToListAsync(ct);
    }

    public Task<string?> Join(string userId, JoinWaitlistRequest request, CancellationToken ct) =>
        Register(userId, request, false, ct);

    public async Task<string?> Restore(string userId, int id, CancellationToken ct)
    {
        var request = await db.WaitlistEntries.Where(e => e.Id == id && e.UserId == userId)
            .Select(e => new JoinWaitlistRequest(e.SessionId, e.PartySize, e.PaymentMethod))
            .SingleOrDefaultAsync(ct);
        return request is null ? "Inscription introuvable." : await Register(userId, request, true, ct);
    }

    private async Task<string?> Register(string userId, JoinWaitlistRequest request, bool restoring, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var session = await db.Sessions.FromSqlInterpolated(
            $"SELECT * FROM \"Session\" WHERE \"Id\" = {request.SessionId} FOR UPDATE").SingleOrDefaultAsync(ct);
        if (session is null || await ReservationsService.CheckAvailability(db, session, ct) != CreateReservationError.None)
            return "Les inscriptions sont fermées pour cette séance.";
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.IsActive, ct))
            return "Votre compte doit être actif.";
        var reservation = await db.Reservations.SingleOrDefaultAsync(r =>
            r.SessionId == session.Id && r.UserId == userId, ct);
        if (reservation is { CancelledAtUtc: null }) return "Vous avez déjà réservé cette séance.";

        var entry = await db.WaitlistEntries.SingleOrDefaultAsync(e => e.UserId == userId && e.SessionId == session.Id, ct);
        if (entry?.Status == WaitlistEntryStatus.Registered)
            return entry.PaymentMethod == request.PaymentMethod && entry.PartySize == request.PartySize
                ? null : "Vous êtes déjà inscrit avec un autre choix. Consultez Mes réservations.";
        if (restoring && entry?.Status != WaitlistEntryStatus.Canceled) return "Cette inscription ne peut plus être réactivée.";
        if (request.PartySize < 1 || request.PartySize > Math.Min(16, session.Capacity))
            return "Le groupe dépasse la capacité de la séance.";
        if (request.PaymentMethod is not ("Subscription" or "Cash")) return "Mode de paiement inconnu.";
        if (request.PaymentMethod == "Subscription" && await SubscriptionChain.Probe(db,
                userId, session.ActivityId, session.StartsAtUtc, request.PartySize, reservation?.Id, ct) is null)
            return "Votre abonnement ne couvre pas toutes les places demandées.";

        if (entry is null)
        {
            entry = new WaitlistEntry { UserId = userId, SessionId = session.Id, Status = WaitlistEntryStatus.Registered };
            db.WaitlistEntries.Add(entry);
        }
        entry.Status = WaitlistEntryStatus.Registered;
        entry.CreatedAtUtc = DateTimeOffset.UtcNow;
        entry.PaymentMethod = request.PaymentMethod;
        entry.PartySize = request.PartySize;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return null;
    }

    public async Task<bool> Cancel(string userId, int id, CancellationToken ct) =>
        await db.WaitlistEntries.Where(e => e.UserId == userId && e.Id == id && e.Status == WaitlistEntryStatus.Registered)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.Status, WaitlistEntryStatus.Canceled), ct) == 1;
}
