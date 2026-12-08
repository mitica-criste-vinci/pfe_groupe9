using System.Data;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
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

        var activityName = session.Activity.Name;
        var message = $"Votre réservation pour {activityName} a été annulée par le gestionnaire.";
        await NotifyUserSafelyAsync(reservation.UserId, "Réservation annulée", message, ct);
        await NotifyManagersSafelyAsync(
            "Réservation annulée",
            $"La réservation n° {reservation.Id} pour {activityName} a été annulée par le gestionnaire.",
            ct);
        return CancelClientReservationResult.Cancelled;
    }

    public async Task<CancelSessionResult> CancelSession(
        int sessionId, CancelSessionRequest request, string managerId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, ct);

        var session = await db.Sessions
            .Include(item => item.Activity)
            .SingleOrDefaultAsync(item => item.Id == sessionId, ct);
        if (session is null) return CancelSessionResult.NotFound;
        if (session.CancellationReason is not null
            || session.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            || session.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase))
            return CancelSessionResult.AlreadyCancelled;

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
        session.Status = "Cancelled";
        session.CancellationReason = reason;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var date = CancellationPolicy.FormatLocal(session.StartsAtUtc);
        var notificationMessage = $"La séance de {session.Activity.Name} du {date} est annulée. Motif : {reason}";
        foreach (var userId in recipients
            .Where(recipient => !string.IsNullOrWhiteSpace(recipient.UserId))
            .Select(recipient => recipient.UserId!)
            .Distinct())
        {
            await NotifyUserSafelyAsync(userId, "Séance annulée", notificationMessage, ct);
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

        logger.LogInformation("Session {SessionId} was cancelled by manager {ManagerId}.", sessionId, managerId);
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

    private sealed record SessionCancellationRecipient(
        string? UserId, string? Email, string FirstName, int PartySize);

    private async Task CancelReservation(
        Reservation reservation,
        bool restoreCredit,
        string managerId,
        string journalComment,
        CancellationToken ct)
    {
        reservation.CancelledAtUtc = DateTimeOffset.UtcNow;
        reservation.CancelledByUserId = managerId;
        reservation.Status = "Cancelled";

        var subscription = reservation.ClientSubscription;
        if (restoreCredit && subscription is not null)
        {
            var total = subscription.SubscriptionPlan.CreditsGranted + await db.SubscriptionAdjustments
                .Where(adjustment => adjustment.ClientSubscriptionId == subscription.Id
                    && adjustment.Kind == AdjustmentKinds.Credits
                    && adjustment.Reason != AdjustmentReasons.ReservationCancelled)
                .SumAsync(adjustment => adjustment.CreditsDelta, ct);
            var before = subscription.CreditsRemaining;
            subscription.CreditsRemaining = Math.Min(before + reservation.PartySize, total);
            if (subscription.CreditsRemaining != before)
            {
                SubscriptionJournal.Record(
                    db,
                    subscription,
                    AdjustmentKinds.Credits,
                    before,
                    subscription.ExpiresAtUtc,
                    AdjustmentReasons.ReservationCancelled,
                    journalComment,
                    managerId);
            }
        }

        foreach (var payment in reservation.Payments.Where(
            payment => payment.Status == PaymentStatuses.Pending))
        {
            payment.Status = PaymentStatuses.Cancelled;
        }

        await db.SaveChangesAsync(ct);
    }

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

        var userIds = users.Select(u => u.Id).ToList();
        var subscriptions = await db.ClientSubscriptions
            .Where(cs => userIds.Contains(cs.UserId)
                && cs.SubscriptionPlan.ActivityId == session.ActivityId
                && cs.CreditsRemaining > 0
                && cs.StartsAtUtc <= session.StartsAtUtc
                && cs.ExpiresAtUtc >= session.StartsAtUtc)
            .OrderBy(cs => cs.ExpiresAtUtc).ThenBy(cs => cs.Id)
            .Select(cs => new
            {
                cs.UserId,
                cs.Id,
                PlanName = cs.SubscriptionPlan.Name,
                cs.CreditsRemaining,
                cs.ExpiresAtUtc
            })
            .ToListAsync(ct);

        return users.Select(u => new ClientSearchResponse(
            u.Id, u.FirstName, u.LastName, u.Email,
            subscriptions
                .Where(s => s.UserId == u.Id)
                .Select(s => new UsableSubscriptionResponse(s.Id, s.PlanName, s.CreditsRemaining, s.ExpiresAtUtc))
                .ToList())).ToList();
    }

    public async Task<AddParticipantOutcome> AddParticipant(
        int sessionId, AddParticipantRequest request, string managerId, CancellationToken ct)
    {
        var useSubscription = string.Equals(request.PaymentMethod, "Subscription", StringComparison.OrdinalIgnoreCase);
        var useCash = string.Equals(request.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase);
        if (!useSubscription && !useCash) return new(AddParticipantResult.InvalidPaymentMethod);
        if (useCash && request.AmountCents is not > 0) return new(AddParticipantResult.InvalidAmount);

        var session = await db.Sessions
            .Include(item => item.Activity)
            .SingleOrDefaultAsync(s => s.Id == sessionId, ct);
        if (session is null) return new(AddParticipantResult.SessionNotFound);
        if (session.CancellationReason is not null
            || session.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            || session.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase))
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
            .CountAsync(r => r.SessionId == sessionId && r.CancelledAtUtc == null, ct);
        if (taken >= session.Capacity) return new(AddParticipantResult.SessionFull);

        ClientSubscription? subscription = null;
        if (useSubscription)
        {
            subscription = await db.ClientSubscriptions
                .Where(cs => cs.UserId == request.UserId
                    && cs.SubscriptionPlan.ActivityId == session.ActivityId
                    && cs.CreditsRemaining > 0
                    && cs.StartsAtUtc <= session.StartsAtUtc
                    && cs.ExpiresAtUtc >= session.StartsAtUtc)
                .OrderBy(cs => cs.ExpiresAtUtc).ThenBy(cs => cs.Id)
                .FirstOrDefaultAsync(ct);
            if (subscription is null) return new(AddParticipantResult.NoValidSubscription);
            subscription.CreditsRemaining -= 1;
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
            reservation.ClientSubscriptionId = subscription?.Id;
        }
        else
        {
            reservation = new Reservation
            {
                SessionId = sessionId,
                UserId = request.UserId,
                Status = "Confirmed",
                ReservedAtUtc = now,
                ClientSubscriptionId = subscription?.Id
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
        await notifications.CreateAsync(
            request.UserId,
            "Inscription ajoutée",
            $"L’équipe Kineline vous a inscrit à {session.Activity.Name}.",
            ct);
        await notifications.CreateForManagersAsync(
            "Réservation modifiée",
            $"Une inscription à {session.Activity.Name} a été ajoutée par l’équipe.",
            ct);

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
