using System.Data;
using System.Globalization;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.ClosurePeriods;
using Kineline.Api.Features.Notifications;
using Kineline.Api.Features.Email;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public class AdminService(
    ApplicationDbContext db,
    INotificationService notifications,
    IEmailService emailService,
    ILogger<AdminService> logger) : IAdminService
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
            .Include(r => r.Session)
                .ThenInclude(session => session.Activity)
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
        await NotifyManagersSafelyAsync(
            "Réservation annulée",
            $"La réservation d’un invité pour {reservation.Session.Activity.Name} a été annulée par le gestionnaire.",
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
                .ThenInclude(session => session.Activity)
            .Include(candidate => candidate.ClientSubscription)
                .ThenInclude(subscription => subscription!.SubscriptionPlan)
            .Include(candidate => candidate.Payments)
            .SingleOrDefaultAsync(candidate => candidate.Id == reservationId, ct);
        if (reservation is null) return CancelClientReservationResult.NotFound;
        if (reservation.UserId is null) return CancelClientReservationResult.NotClientReservation;
        if (reservation.CancelledAtUtc is not null) return CancelClientReservationResult.AlreadyCancelled;

        var session = reservation.Session;
        if (session.CancellationReason is not null
            || session.Status == SessionStatus.Cancelled)
            return CancelClientReservationResult.SessionCancelled;

        if (session.StartsAtUtc <= DateTimeOffset.UtcNow)
            return CancelClientReservationResult.SessionAlreadyStarted;

        await CancelReservation(
            reservation,
            restoreCredit: true,
            managerId,
            $"Annulation par le gestionnaire de la réservation n° {reservation.Id} ({reservation.PartySize} place(s)).",
            ct);

        // Places payées à l’unité : Kinéline les rembourse.
        var refundedCents = RefundUnitPayments(reservation);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var activityName = session.Activity.Name;
        var message = $"Votre réservation pour {activityName} a été annulée par le gestionnaire.";
        message += RefundMessage(refundedCents);
        await NotifyUserSafelyAsync(reservation.UserId, "Réservation annulée", message, ct);
        await NotifyManagersSafelyAsync(
            "Réservation annulée",
            $"La réservation n° {reservation.Id} pour {activityName} a été annulée par le gestionnaire.",
            ct);
        return CancelClientReservationResult.Cancelled;
    }

    public async Task<CancelSessionResult> CancelSession(
        int sessionId, CancelSessionRequest request, string? managerId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, ct);

        var session = await db.Sessions
            .Include(item => item.Activity)
            .SingleOrDefaultAsync(item => item.Id == sessionId, ct);
        if (session is null) return CancelSessionResult.NotFound;
        if (session.CancellationReason is not null
            || session.Status == SessionStatus.Cancelled)
            return CancelSessionResult.AlreadyCancelled;
        if (session.StartsAtUtc <= DateTimeOffset.UtcNow) return CancelSessionResult.AlreadyStarted;

        var recipients = await db.Reservations
            .Where(reservation => reservation.SessionId == sessionId
                && reservation.CancelledAtUtc == null)
            .Select(reservation => new SessionCancellationRecipient(
                reservation.UserId,
                reservation.User != null ? reservation.User.Email : reservation.GuestEmail,
                reservation.User != null ? reservation.User.FirstName : reservation.GuestFirstName ?? "",
                reservation.PartySize))
            .ToListAsync(ct);

        var reason = request.Reason.Trim();
        session.Status = SessionStatus.Cancelled;
        session.CancellationReason = reason;

        // Annulation par Kinéline : chaque réservation est annulée et le crédit rendu ;
        // l’abonnement utilisé est prolongé d’une semaine à partir de sa fin actuelle.
        // Le recalcul de la chaîne réaffecte ensuite les séances déjà prises sur l’abonnement suivant.
        var reservations = await db.Reservations
            .Include(reservation => reservation.ClientSubscription)
            .Include(reservation => reservation.Payments)
            .Where(reservation => reservation.SessionId == sessionId && reservation.CancelledAtUtc == null)
            .ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;
        var date = CancellationPolicy.FormatLocal(session.StartsAtUtc);
        var extended = new List<ClientSubscription>();
        var refunds = new Dictionary<string, int>();
        foreach (var reservation in reservations)
        {
            reservation.CancelledAtUtc = now;
            reservation.CancelledByUserId = managerId;
            reservation.Status = ReservationStatuses.Cancelled;
            foreach (var payment in reservation.Payments.Where(payment => payment.Status == PaymentStatuses.Pending))
                payment.Status = PaymentStatuses.Cancelled;

            if (reservation.ClientSubscription is { } subscription && !extended.Contains(subscription))
            {
                var expiresBefore = subscription.ExpiresAtUtc;
                subscription.ExpiresAtUtc = expiresBefore.AddDays(KinelineCancellationExtensionDays);
                SubscriptionJournal.Record(db, subscription, AdjustmentKinds.Extension, subscription.CreditsRemaining,
                    expiresBefore, AdjustmentReasons.KinelineCancellation,
                    $"Séance du {date} annulée par Kinéline : {reason}",
                    managerId);
                extended.Add(subscription);
            }

            // Places payées à l’unité (séance sans abonnement, invités) : Kinéline les rembourse.
            var refunded = RefundUnitPayments(reservation);
            if (refunded > 0 && reservation.UserId is not null)
                refunds[reservation.UserId] = refunds.GetValueOrDefault(reservation.UserId) + refunded;
        }

        await db.SaveChangesAsync(ct);

        foreach (var userId in reservations
            .Where(reservation => reservation.ClientSubscription is not null && reservation.UserId is not null)
            .Select(reservation => reservation.UserId!)
            .Distinct())
        {
            await SubscriptionChain.Recalculate(db, userId, session.ActivityId, ct);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var notificationMessage = $"La séance de {session.Activity.Name} du {date} est annulée. Motif : {reason}"
            + (reason.EndsWith('.') || reason.EndsWith('!') || reason.EndsWith('?') ? "" : ".");
        foreach (var userId in recipients
            .Where(recipient => !string.IsNullOrWhiteSpace(recipient.UserId))
            .Select(recipient => recipient.UserId!)
            .Distinct())
        {
            var message = notificationMessage;
            var subscription = reservations
                .FirstOrDefault(reservation => reservation.UserId == userId)?.ClientSubscription;
            if (subscription is not null)
                message += $" La séance vous est rendue et votre abonnement est prolongé d’une semaine " +
                           $"(jusqu’au {CancellationPolicy.LocalDate(subscription.ExpiresAtUtc).ToString("dd'/'MM'/'yyyy")}).";
            message += RefundMessage(refunds.GetValueOrDefault(userId));
            await NotifyUserSafelyAsync(userId, "Séance annulée", message, ct);
        }

        foreach (var recipient in recipients.Where(item => !string.IsNullOrWhiteSpace(item.Email)))
        {
            try
            {
                await emailService.SendSessionCancellationAsync(new SessionCancellationEmailDetails(
                    recipient.Email!,
                    recipient.FirstName,
                    session.Activity.Name,
                    session.StartsAtUtc,
                    recipient.PartySize,
                    reason), ct);
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Unable to send session cancellation email for session {SessionId}.", sessionId);
            }
        }

        logger.LogInformation("Session {SessionId} was cancelled by {Actor}.",
            sessionId, managerId ?? "an automatic process (holiday closure or low attendance)");
        return CancelSessionResult.Cancelled;
    }

    private async Task NotifyUserSafelyAsync(
        string userId, string title, string message, CancellationToken ct)
    {
        try
        {
            await notifications.CreateAsync(userId, title, message, ct);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to create notification for user {UserId}.", userId);
        }
    }

    private async Task NotifyManagersSafelyAsync(string title, string message, CancellationToken ct)
    {
        try
        {
            await notifications.CreateForManagersAsync(title, message, ct);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to create manager notifications for a cancellation.");
        }
    }

    /// <summary>
    /// Annulation par Kinéline : les places payées à l’unité pour cette réservation (séance sans
    /// abonnement, invités) sont remboursées. Renvoie le montant remboursé, en centimes.
    /// Les séances prises sur un abonnement ne sont pas concernées : la séance est rendue sur l’abonnement.
    /// </summary>
    private static int RefundUnitPayments(Reservation reservation)
    {
        var refunded = 0;
        foreach (var payment in reservation.Payments.Where(payment => payment.Status == PaymentStatuses.Paid))
        {
            payment.Status = PaymentStatuses.Refunded;
            refunded += payment.AmountCents;
        }
        return refunded;
    }

    /// <summary>Fin du message au client quand un montant lui est remboursé.</summary>
    private static string RefundMessage(int refundedCents) =>
        refundedCents > 0
            ? $" Le montant payé ({(refundedCents / 100m).ToString("0.00", CultureInfo.GetCultureInfo("fr-BE"))} €) vous est remboursé."
            : "";

    private sealed record SessionCancellationRecipient(
        string? UserId, string? Email, string FirstName, int PartySize);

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

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var session = await db.Sessions
            .Include(item => item.Activity)
            .SingleOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null) return new(AddParticipantResult.SessionNotFound);
        if (await db.ClosurePeriods.AnyAsync(period =>
                session.StartsAtUtc >= period.StartsAtUtc
                && session.StartsAtUtc < period.EndsAtUtc, ct))
            return new(AddParticipantResult.ClosurePeriod);
        if (BelgianPublicHolidays.IsHoliday(session.StartsAtUtc))
            return new(AddParticipantResult.ClosurePeriod);
        if (session.CancellationReason is not null
            || session.Status == SessionStatus.Cancelled)
            return new(AddParticipantResult.SessionCancelled);

        var client = await db.Users
            .Where(user => user.Id == request.UserId && user.IsActive)
            .Select(user => new { user.FirstName, user.Email })
            .SingleOrDefaultAsync(ct);
        if (client is null) return new(AddParticipantResult.ClientNotFound);

        var existing = await db.Reservations
            .SingleOrDefaultAsync(r => r.SessionId == sessionId && r.UserId == request.UserId, ct);
        if (existing is not null && existing.CancelledAtUtc is null)
            return new(AddParticipantResult.AlreadyRegistered);

        var taken = await db.Reservations
            .Where(r => r.SessionId == sessionId && r.CancelledAtUtc == null)
            .SumAsync(r => r.PartySize, ct);
        if (taken >= session.Capacity || await db.WaitlistEntries.AnyAsync(e =>
            e.SessionId == sessionId && e.Status == WaitlistEntryStatus.Registered, ct)) return new(AddParticipantResult.SessionFull);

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
            reservation.PartySize = 1;
            reservation.InvitedCount = 0;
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

        await notifications.CreateAsync(
            request.UserId,
            "Inscription ajoutée",
            $"L’équipe Kineline vous a inscrit à {session.Activity.Name}.",
            ct);
        await notifications.CreateForManagersAsync(
            "Réservation modifiée",
            $"Une inscription à {session.Activity.Name} a été ajoutée par l’équipe.",
            ct);

        await transaction.CommitAsync(ct);

        if (!string.IsNullOrWhiteSpace(client.Email))
        {
            try
            {
                await emailService.SendReservationConfirmationAsync(new ReservationEmailDetails(
                    client.Email,
                    client.FirstName,
                    session.Activity.Name,
                    session.StartsAtUtc,
                    session.DurationMinutes,
                    1,
                    useSubscription ? "Abonnement" : "Espèces",
                    "Payé"),
                    ct);
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Unable to send confirmation email for manager-created reservation {ReservationId}.",
                    reservation.Id);
            }
        }

        return new(AddParticipantResult.Added, reservation.Id);
    }
}
