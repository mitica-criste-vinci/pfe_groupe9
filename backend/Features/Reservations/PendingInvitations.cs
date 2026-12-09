using Kineline.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

/// <summary>
/// Réservations avec invités en attente de paiement (<see cref="ReservationStatuses.PendingPayment"/>).
/// Les places sont gardées tant que la page de paiement est valable. Sans paiement en cours,
/// la réservation est annulée : les places sont libérées et la séance est rendue à l’abonnement.
/// Appelé par le worker de la liste d’attente, avant chaque réservation et après un paiement raté.
/// </summary>
public static class PendingInvitations
{
    public static async Task<int> Release(
        ApplicationDbContext db,
        CancellationToken ct,
        int? sessionId = null,
        int? reservationId = null,
        string? userId = null)
    {
        var now = DateTimeOffset.UtcNow;

        // Les pages de paiement expirées sont clôturées (mise à jour conditionnelle : un paiement
        // réglé entre-temps n’est jamais écrasé).
        // (Identifiants lus d’abord : EF ne traduit pas un ExecuteUpdate filtré par une navigation.)
        var expiredIds = await db.Payments
            .Where(payment => payment.Status == PaymentStatuses.Pending
                && payment.ExpiresAtUtc <= now
                && payment.Reservation != null
                && payment.Reservation.Status == ReservationStatuses.PendingPayment
                && (sessionId == null || payment.Reservation.SessionId == sessionId)
                && (reservationId == null || payment.ReservationId == reservationId)
                && (userId == null || payment.Reservation.UserId == userId))
            .Select(payment => payment.Id)
            .ToListAsync(ct);
        if (expiredIds.Count > 0)
        {
            await db.Payments
                .Where(payment => expiredIds.Contains(payment.Id) && payment.Status == PaymentStatuses.Pending)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(payment => payment.Status, PaymentStatuses.Expired)
                    .SetProperty(payment => payment.FailureReason, "La page de paiement a expiré."), ct);
        }

        var stale = await db.Reservations
            .Where(reservation => reservation.Status == ReservationStatuses.PendingPayment
                && reservation.CancelledAtUtc == null
                && (sessionId == null || reservation.SessionId == sessionId)
                && (reservationId == null || reservation.Id == reservationId)
                && (userId == null || reservation.UserId == userId)
                && !reservation.Payments.Any(payment =>
                    payment.Status == PaymentStatuses.Pending && payment.ExpiresAtUtc > now))
            .ToListAsync(ct);
        if (stale.Count == 0) return 0;

        foreach (var reservation in stale)
        {
            reservation.Status = ReservationStatuses.Cancelled;
            reservation.CancelledAtUtc = now;
        }
        await db.SaveChangesAsync(ct);

        foreach (var owner in stale.Where(reservation => reservation.UserId is not null)
                     .Select(reservation => reservation.UserId!)
                     .Distinct())
        {
            await SubscriptionChain.Recalculate(db, owner, 0, ct);
        }
        await db.SaveChangesAsync(ct);

        return stale.Count;
    }
}
