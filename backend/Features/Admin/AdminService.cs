using System.Data;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public class AdminService(ApplicationDbContext db) : IAdminService
{
    public async Task<SessionParticipantsResponse?> GetSessionParticipants(int sessionId, CancellationToken ct)
    {
        var session = await db.Sessions
            .Where(s => s.Id == sessionId)
            .Select(s => new
            {
                s.Id,
                ActivityName = s.Activity.Name,
                s.CoachName,
                s.StartsAtUtc,
                s.DurationMinutes,
                s.Capacity,
                s.Status
            })
            .SingleOrDefaultAsync(ct);
        if (session is null) return null;

        var participants = await db.Reservations
            .Where(r => r.SessionId == sessionId && r.CancelledAtUtc == null)
            .OrderBy(r => r.ReservedAtUtc)
            .ThenBy(r => r.Id)
            .Select(r => new ParticipantResponse(
                r.Id,
                r.UserId,
                r.User != null ? r.User.FirstName : r.GuestFirstName!,
                r.User != null ? r.User.LastName : r.GuestLastName!,
                r.User != null ? r.User.Email ?? "" : r.GuestEmail!,
                r.ClientSubscriptionId != null
                    ? "Subscription"
                    : r.Payments.OrderByDescending(p => p.Id).Select(p => p.Method).FirstOrDefault(),
                r.Payments.OrderByDescending(p => p.Id).Select(p => p.Status).FirstOrDefault(),
                r.AttendanceStatus,
                r.PartySize))
            .ToListAsync(ct);

        return new SessionParticipantsResponse(
            session.Id,
            session.ActivityName,
            session.CoachName,
            session.StartsAtUtc,
            session.DurationMinutes,
            session.Capacity,
            session.Status,
            participants.Sum(p => p.PartySize),
            participants);
    }

    public async Task<RemoveParticipantResult> RemoveParticipant(
        int reservationId, bool restoreCredit, string managerId, CancellationToken ct)
    {
        var reservation = await db.Reservations
            .Include(r => r.ClientSubscription)
                .ThenInclude(s => s!.SubscriptionPlan)
            .Include(r => r.Payments)
            .SingleOrDefaultAsync(r => r.Id == reservationId, ct);
        if (reservation is null) return RemoveParticipantResult.NotFound;
        if (reservation.CancelledAtUtc is not null) return RemoveParticipantResult.AlreadyCancelled;
        if (reservation.UserId is not null) return RemoveParticipantResult.NotGuestReservation;

        await CancelReservation(
            reservation,
            restoreCredit,
            managerId,
            $"Désinscription de la réservation n° {reservation.Id} ({reservation.PartySize} place(s)).",
            ct);
        return RemoveParticipantResult.Removed;
    }

    public async Task<CancelClientReservationResult> CancelClientReservation(
        int reservationId, string managerId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, ct);

        var reservation = await db.Reservations
            .Include(candidate => candidate.Session)
            .Include(candidate => candidate.ClientSubscription)
                .ThenInclude(subscription => subscription!.SubscriptionPlan)
            .Include(candidate => candidate.Payments)
            .SingleOrDefaultAsync(candidate => candidate.Id == reservationId, ct);
        if (reservation is null) return CancelClientReservationResult.NotFound;
        if (reservation.UserId is null) return CancelClientReservationResult.NotClientReservation;
        if (reservation.CancelledAtUtc is not null) return CancelClientReservationResult.AlreadyCancelled;

        var session = reservation.Session;
        if (session.CancellationReason is not null
            || session.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            || session.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase))
            return CancelClientReservationResult.SessionCancelled;

        if (session.StartsAtUtc <= DateTimeOffset.UtcNow)
            return CancelClientReservationResult.SessionAlreadyStarted;

        await CancelReservation(
            reservation,
            restoreCredit: true,
            managerId,
            $"Annulation par le gestionnaire de la réservation n° {reservation.Id} ({reservation.PartySize} place(s)).",
            ct);
        await transaction.CommitAsync(ct);
        return CancelClientReservationResult.Cancelled;
    }

    private async Task CancelReservation(
        Reservation reservation,
        bool restoreCredit,
        string managerId,
        string journalComment,
        CancellationToken ct)
    {
        var subscription = reservation.ClientSubscription;
        reservation.CancelledAtUtc = DateTimeOffset.UtcNow;
        reservation.CancelledByUserId = managerId;
        // Sans remboursement, la séance reste décomptée de l’abonnement.
        reservation.Status = !restoreCredit && subscription is not null
            ? ReservationStatuses.LateCancelled
            : ReservationStatuses.Cancelled;

        foreach (var payment in reservation.Payments.Where(
            payment => payment.Status == PaymentStatuses.Pending))
        {
            payment.Status = PaymentStatuses.Cancelled;
        }

        await db.SaveChangesAsync(ct);

        if (restoreCredit && subscription is not null && reservation.UserId is not null)
        {
            var before = subscription.CreditsRemaining;
            var expiresBefore = subscription.ExpiresAtUtc;
            await SubscriptionChain.Recalculate(db, reservation.UserId, subscription.SubscriptionPlan.ActivityId, ct);
            if (subscription.CreditsRemaining != before)
            {
                SubscriptionJournal.Record(
                    db,
                    subscription,
                    AdjustmentKinds.Credits,
                    before,
                    expiresBefore,
                    AdjustmentReasons.ReservationCancelled,
                    journalComment,
                    managerId);
            }
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>
    /// Kinéline annule une séance (coach absent, fermeture…). Pour chaque inscrit :
    /// réservation annulée, crédit rendu, abonnement prolongé d’une semaine à partir de sa fin
    /// actuelle, notification. La chaîne est ensuite recalculée : une séance déjà réservée sur
    /// l’abonnement suivant revient sur celui-ci, et le suivant commence plus tard.
    /// </summary>
    public async Task<CancelSessionOutcome> CancelSession(
        int sessionId, string reason, string managerId, CancellationToken ct)
    {
        reason = reason.Trim();
        if (reason.Length == 0) return new(CancelSessionResult.ReasonRequired);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

        var session = await db.Sessions
            .Include(s => s.Activity)
            .SingleOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null) return new(CancelSessionResult.NotFound);
        if (session.CancellationReason is not null
            || session.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            || session.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase))
            return new(CancelSessionResult.AlreadyCancelled);
        if (session.StartsAtUtc <= DateTimeOffset.UtcNow) return new(CancelSessionResult.AlreadyStarted);

        session.Status = "Cancelled";
        session.CancellationReason = reason;

        var reservations = await db.Reservations
            .Include(r => r.ClientSubscription)
            .Include(r => r.Payments)
            .Where(r => r.SessionId == sessionId && r.CancelledAtUtc == null)
            .ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;
        var extended = new List<ClientSubscription>();
        foreach (var reservation in reservations)
        {
            reservation.CancelledAtUtc = now;
            reservation.CancelledByUserId = managerId;
            reservation.Status = ReservationStatuses.Cancelled;
            foreach (var payment in reservation.Payments.Where(p => p.Status == PaymentStatuses.Pending))
                payment.Status = PaymentStatuses.Cancelled;

            if (reservation.ClientSubscription is { } subscription && !extended.Contains(subscription))
            {
                var expiresBefore = subscription.ExpiresAtUtc;
                subscription.ExpiresAtUtc = expiresBefore.AddDays(KinelineCancellationExtensionDays);
                SubscriptionJournal.Record(db, subscription, AdjustmentKinds.Extension, subscription.CreditsRemaining,
                    expiresBefore, AdjustmentReasons.KinelineCancellation,
                    $"Séance du {CancellationPolicy.FormatLocal(session.StartsAtUtc)} annulée par Kinéline : {reason}",
                    managerId);
                extended.Add(subscription);
            }
        }

        await db.SaveChangesAsync(ct);

        foreach (var userId in reservations.Where(r => r.ClientSubscription is not null).Select(r => r.UserId!).Distinct())
            await SubscriptionChain.Recalculate(db, userId, session.ActivityId, ct);

        foreach (var reservation in reservations.Where(r => r.UserId is not null))
        {
            var message = $"Votre séance {session.Activity.Name} du {CancellationPolicy.FormatLocal(session.StartsAtUtc)} " +
                          $"est annulée par Kinéline ({reason}).";
            if (reservation.ClientSubscription is { } subscription)
                message += $" La séance vous est rendue et votre abonnement est prolongé d’une semaine " +
                           $"(jusqu’au {CancellationPolicy.FormatLocal(subscription.ExpiresAtUtc)}). " +
                           "Vous pouvez réserver une autre séance.";
            db.Notifications.Add(new Notification
            {
                UserId = reservation.UserId!,
                Title = "Séance annulée",
                Message = message,
                CreatedAtUtc = now
            });
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(CancelSessionResult.Cancelled, reservations.Count);
    }

    private const int KinelineCancellationExtensionDays = 7;

    public async Task<IReadOnlyList<ClientSearchResponse>?> SearchClients(
        string search, int sessionId, CancellationToken ct)
    {
        var session = await db.Sessions
            .Where(s => s.Id == sessionId)
            .Select(s => new { s.ActivityId, s.StartsAtUtc })
            .SingleOrDefaultAsync(ct);
        if (session is null) return null;

        var escaped = search.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        var pattern = $"%{escaped}%";

        var users = await db.Users
            .Where(u => u.IsActive
                && db.UserRoles.Any(ur => ur.UserId == u.Id
                    && db.Roles.Any(role => role.Id == ur.RoleId && role.Name == "Client"))
                && (EF.Functions.ILike(u.FirstName, pattern)
                    || EF.Functions.ILike(u.LastName, pattern)
                    || EF.Functions.ILike(u.Email!, pattern)
                    || EF.Functions.ILike(u.FirstName + " " + u.LastName, pattern)))
            .OrderBy(u => u.LastName).ThenBy(u => u.FirstName)
            .Take(20)
            .Select(u => new { u.Id, u.FirstName, u.LastName, Email = u.Email ?? "" })
            .ToListAsync(ct);

        // Pour chaque client : l’abonnement que la chaîne utiliserait pour cette séance.
        var results = new List<ClientSearchResponse>();
        foreach (var u in users)
        {
            var existingId = await db.Reservations
                .Where(r => r.SessionId == sessionId && r.UserId == u.Id)
                .Select(r => (int?)r.Id)
                .FirstOrDefaultAsync(ct);
            var probe = await SubscriptionChain.Probe(db, u.Id, session.ActivityId, session.StartsAtUtc, 1, existingId, ct);
            results.Add(new ClientSearchResponse(
                u.Id, u.FirstName, u.LastName, u.Email,
                probe is null
                    ? []
                    : [new UsableSubscriptionResponse(probe.SubscriptionId, probe.PlanName, probe.CreditsRemaining, probe.ExpiresAtUtc)]));
        }
        return results;
    }

    public async Task<AddParticipantOutcome> AddParticipant(
        int sessionId, AddParticipantRequest request, string managerId, CancellationToken ct)
    {
        var useSubscription = string.Equals(request.PaymentMethod, "Subscription", StringComparison.OrdinalIgnoreCase);
        var useCash = string.Equals(request.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase);
        if (!useSubscription && !useCash) return new(AddParticipantResult.InvalidPaymentMethod);
        if (useCash && request.AmountCents is not > 0) return new(AddParticipantResult.InvalidAmount);

        var session = await db.Sessions.SingleOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null) return new(AddParticipantResult.SessionNotFound);
        if (session.CancellationReason is not null
            || session.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            || session.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase))
            return new(AddParticipantResult.SessionCancelled);

        var clientExists = await db.Users.AnyAsync(u => u.Id == request.UserId && u.IsActive, ct);
        if (!clientExists) return new(AddParticipantResult.ClientNotFound);

        var existing = await db.Reservations
            .SingleOrDefaultAsync(r => r.SessionId == sessionId && r.UserId == request.UserId, ct);
        if (existing is not null && existing.CancelledAtUtc is null)
            return new(AddParticipantResult.AlreadyRegistered);

        var taken = await db.Reservations
            .CountAsync(r => r.SessionId == sessionId && r.CancelledAtUtc == null, ct);
        if (taken >= session.Capacity) return new(AddParticipantResult.SessionFull);

        int? subscriptionId = null;
        if (useSubscription)
        {
            var probe = await SubscriptionChain.Probe(
                db, request.UserId, session.ActivityId, session.StartsAtUtc, 1, existing?.Id, ct);
            if (probe is null) return new(AddParticipantResult.NoValidSubscription);
            subscriptionId = probe.SubscriptionId;
        }

        var now = DateTimeOffset.UtcNow;
        Reservation reservation;
        if (existing is not null)
        {
            reservation = existing;
            reservation.Status = "Confirmed";
            reservation.ReservedAtUtc = now;
            reservation.CancelledAtUtc = null;
            reservation.CancelledByUserId = null;
            reservation.AttendanceStatus = null;
            reservation.AttendanceMarkedByUserId = null;
            reservation.AttendanceMarkedAtUtc = null;
            reservation.ClientSubscriptionId = subscriptionId;
        }
        else
        {
            reservation = new Reservation
            {
                SessionId = sessionId,
                UserId = request.UserId,
                Status = "Confirmed",
                ReservedAtUtc = now,
                ClientSubscriptionId = subscriptionId
            };
            db.Reservations.Add(reservation);
        }

        if (useCash)
        {
            db.Payments.Add(new Payment
            {
                Reservation = reservation,
                UserId = request.UserId,
                CreatedAtUtc = now,
                AmountCents = request.AmountCents!.Value,
                Method = "Cash",
                Status = "Paid",
                PaidAtUtc = now,
                RecordedByUserId = managerId
            });
        }

        await db.SaveChangesAsync(ct);
        if (useSubscription)
        {
            await SubscriptionChain.Recalculate(db, request.UserId, session.ActivityId, ct);
            await db.SaveChangesAsync(ct);
        }
        return new(AddParticipantResult.Added, reservation.Id);
    }
}
