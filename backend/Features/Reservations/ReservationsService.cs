using System.Data;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.Notifications;
using Kineline.Api.Features.Email;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Services;

public sealed class ReservationsService(
    ApplicationDbContext db,
    INotificationService notifications,
    IEmailService emailService,
    ILogger<ReservationsService> logger) : IReservationsService
{
    // The prototype uses the one-shot price shown in the project mock-up: 17 €.
    private const int OneShotPriceCents = 1700;
    private static readonly TimeSpan BookingCutoff = TimeSpan.FromMinutes(30);

    public async Task<IReadOnlyList<MyReservationResponse>> GetMine(
        string userId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var rows = await db.Reservations
            .AsNoTracking()
            .Where(reservation => reservation.UserId == userId)
            .OrderBy(reservation => reservation.Session.StartsAtUtc)
            .ThenBy(reservation => reservation.Id)
            .Select(reservation => new
            {
                reservation.Id,
                reservation.SessionId,
                ActivityName = reservation.Session.Activity.Name,
                reservation.Session.StartsAtUtc,
                reservation.Session.DurationMinutes,
                reservation.PartySize,
                UsesSubscription = reservation.ClientSubscriptionId != null,
                reservation.Status,
                reservation.CancelledAtUtc,
                reservation.AttendanceStatus,
                SessionStatus = reservation.Session.Status,
                reservation.Session.CancellationReason
            })
            .ToListAsync(ct);

        return rows.Select(reservation =>
        {
            var deadline = CancellationPolicy.DeadlineFor(reservation.StartsAtUtc);
            var sessionCancelled = reservation.CancellationReason is not null
                || reservation.SessionStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
                || reservation.SessionStatus.Equals("Canceled", StringComparison.OrdinalIgnoreCase);
            var reservationCancelled = reservation.CancelledAtUtc is not null
                || reservation.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
                || reservation.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase);

            return new MyReservationResponse(
                reservation.Id,
                reservation.SessionId,
                reservation.ActivityName,
                reservation.StartsAtUtc,
                reservation.DurationMinutes,
                reservation.PartySize,
                reservation.UsesSubscription,
                reservation.Status,
                reservation.CancelledAtUtc,
                reservation.AttendanceStatus,
                deadline,
                !sessionCancelled
                    && !reservationCancelled
                    && reservation.StartsAtUtc > now
                    && now <= deadline);
        }).ToList();
    }

    public async Task<CancelMineResult> CancelMine(
        int reservationId, string userId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, ct);

        var reservation = await db.Reservations
            .Include(candidate => candidate.Session)
                .ThenInclude(session => session.Activity)
            .Include(candidate => candidate.ClientSubscription)
                .ThenInclude(subscription => subscription!.SubscriptionPlan)
            .Include(candidate => candidate.Payments)
            .SingleOrDefaultAsync(candidate =>
                candidate.Id == reservationId && candidate.UserId == userId, ct);
        if (reservation is null) return new(CancelMineError.NotFound);
        if (reservation.CancelledAtUtc is not null)
            return new(CancelMineError.AlreadyCancelled);

        var session = reservation.Session;
        if (session.CancellationReason is not null
            || session.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            || session.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase))
            return new(CancelMineError.SessionCancelled);

        var now = DateTimeOffset.UtcNow;
        if (session.StartsAtUtc <= now)
            return new(CancelMineError.SessionAlreadyStarted);

        var deadline = CancellationPolicy.DeadlineFor(session.StartsAtUtc);
        if (now > deadline)
            return new(CancelMineError.DeadlinePassed, deadline);

        reservation.CancelledAtUtc = now;
        reservation.CancelledByUserId = userId;
        reservation.Status = "Cancelled";

        var subscription = reservation.ClientSubscription;
        if (subscription is not null)
        {
            var totalCredits = subscription.SubscriptionPlan.CreditsGranted
                + await db.SubscriptionAdjustments
                    .Where(adjustment => adjustment.ClientSubscriptionId == subscription.Id
                        && adjustment.Kind == AdjustmentKinds.Credits
                        && adjustment.Reason != AdjustmentReasons.ReservationCancelled)
                    .SumAsync(adjustment => adjustment.CreditsDelta, ct);
            var creditsBefore = subscription.CreditsRemaining;
            subscription.CreditsRemaining = Math.Min(
                creditsBefore + reservation.PartySize, totalCredits);

            if (subscription.CreditsRemaining != creditsBefore)
            {
                SubscriptionJournal.Record(
                    db,
                    subscription,
                    AdjustmentKinds.Credits,
                    creditsBefore,
                    subscription.ExpiresAtUtc,
                    AdjustmentReasons.ReservationCancelled,
                    $"Annulation par le client de la réservation n° {reservation.Id} ({reservation.PartySize} place(s)).",
                    userId);
            }
        }

        foreach (var payment in reservation.Payments.Where(
            payment => payment.Status == PaymentStatuses.Pending))
        {
            payment.Status = PaymentStatuses.Cancelled;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        try
        {
            await notifications.CreateForManagersAsync(
                "Réservation annulée",
                $"Le client a annulé sa réservation n° {reservation.Id} pour {session.Activity.Name}.",
                ct);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Unable to create manager notifications for cancelled reservation {ReservationId}.",
                reservation.Id);
        }

        return new(CancelMineError.Cancelled);
    }

    public async Task<ReservationOptionsResponse?> GetOptions(
        int sessionId, string? userId, CancellationToken ct)
    {
        var session = await db.Sessions
            .Where(s => s.Id == sessionId)
            .Select(s => new
            {
                s.Id,
                ActivityName = s.Activity.Name,
                s.ActivityId,
                s.StartsAtUtc,
                s.DurationMinutes,
                s.Capacity,
                s.Status,
                s.CancellationReason,
                ReservedCount = s.Reservations.Where(r => r.CancelledAtUtc == null).Sum(r => (int?)r.PartySize) ?? 0
            })
            .SingleOrDefaultAsync(ct);

        if (session is null) return null;

        List<ReservationSubscriptionOption> subscriptions = [];
        if (userId is not null)
        {
            subscriptions = await db.ClientSubscriptions
                .Where(subscription => subscription.UserId == userId
                    && subscription.SubscriptionPlan.ActivityId == session.ActivityId
                    && subscription.Status.ToLower() == "active"
                    && subscription.CreditsRemaining > 0
                    && subscription.StartsAtUtc <= session.StartsAtUtc
                    && subscription.ExpiresAtUtc >= session.StartsAtUtc)
                .OrderBy(subscription => subscription.ExpiresAtUtc)
                .ThenBy(subscription => subscription.Id)
                .Select(subscription => new ReservationSubscriptionOption(
                    subscription.Id,
                    subscription.SubscriptionPlan.Name,
                    subscription.CreditsRemaining,
                    subscription.ExpiresAtUtc))
                .ToListAsync(ct);
        }

        return new ReservationOptionsResponse(
            session.Id,
            session.ActivityName,
            session.StartsAtUtc,
            session.DurationMinutes,
            session.Capacity,
            session.ReservedCount,
            session.Status,
            session.CancellationReason,
            OneShotPriceCents,
            subscriptions);
    }

    public async Task<CreateReservationResult> Create(
        CreateReservationRequest request, string? userId, CancellationToken ct)
    {
        var guestFirstName = request.GuestFirstName?.Trim();
        var guestLastName = request.GuestLastName?.Trim();
        var guestEmail = request.GuestEmail?.Trim();
        var recipientEmail = guestEmail;
        var recipientFirstName = guestFirstName;
        if (request.PartySize is < 1 or > 16)
            return new(CreateReservationError.InvalidPartySize);
        var isGuest = userId is null;
        if (isGuest && (string.IsNullOrWhiteSpace(guestFirstName)
            || string.IsNullOrWhiteSpace(guestLastName)
            || string.IsNullOrWhiteSpace(guestEmail)
            || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(guestEmail)))
            return new(CreateReservationError.GuestDetailsRequired);
        var useSubscription = string.Equals(
            request.PaymentMethod, "Subscription", StringComparison.OrdinalIgnoreCase);
        var useCash = string.Equals(
            request.PaymentMethod, "Cash", StringComparison.OrdinalIgnoreCase);
        if (!useSubscription && !useCash)
            return new(CreateReservationError.InvalidPaymentMethod);
        if (isGuest && useSubscription)
            return new(CreateReservationError.NoValidSubscription);

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, ct);

        var session = await db.Sessions
            .Include(item => item.Activity)
            .SingleOrDefaultAsync(s => s.Id == request.SessionId, ct);
        if (session is null) return new(CreateReservationError.SessionNotFound);

        if (session.CancellationReason is not null
            || session.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            || session.Status.Equals("Canceled", StringComparison.OrdinalIgnoreCase))
            return new(CreateReservationError.SessionUnavailable);

        if (session.StartsAtUtc <= DateTimeOffset.UtcNow.Add(BookingCutoff))
            return new(CreateReservationError.BookingClosed);

        if (userId is not null)
        {
            var accountIsActive = await db.Users.AnyAsync(
                user => user.Id == userId && user.IsActive, ct);
            if (!accountIsActive) return new(CreateReservationError.AccountInactive);

            var user = await db.Users
                .AsNoTracking()
                .Where(candidate => candidate.Id == userId)
                .Select(candidate => new { candidate.Email, candidate.FirstName })
                .SingleOrDefaultAsync(ct);
            recipientEmail = user?.Email;
            recipientFirstName = user?.FirstName;
        }

        var existing = userId is null ? null : await db.Reservations
            .SingleOrDefaultAsync(r => r.SessionId == session.Id && r.UserId == userId, ct);
        if (existing is not null && existing.CancelledAtUtc is null)
            return new(CreateReservationError.AlreadyReserved);

        var reservedCount = await db.Reservations
            .Where(r => r.SessionId == session.Id && r.CancelledAtUtc == null)
            .SumAsync(r => (int?)r.PartySize, ct) ?? 0;
        if (reservedCount + request.PartySize > session.Capacity)
            return new(CreateReservationError.SessionFull);

        ClientSubscription? subscription = null;
        if (useSubscription)
        {
            var subscriptions = db.ClientSubscriptions
                .Where(candidate => candidate.UserId == userId
                    && candidate.SubscriptionPlan.ActivityId == session.ActivityId
                    && candidate.Status.ToLower() == "active"
                    && candidate.CreditsRemaining >= request.PartySize
                    && candidate.StartsAtUtc <= session.StartsAtUtc
                    && candidate.ExpiresAtUtc >= session.StartsAtUtc);

            if (request.ClientSubscriptionId is int selectedId)
                subscriptions = subscriptions.Where(candidate => candidate.Id == selectedId);

            subscription = await subscriptions
                .OrderBy(candidate => candidate.ExpiresAtUtc)
                .ThenBy(candidate => candidate.Id)
                .FirstOrDefaultAsync(ct);

            if (subscription is null)
                return new(CreateReservationError.NoValidSubscription);

            subscription.CreditsRemaining -= request.PartySize;
        }

        var now = DateTimeOffset.UtcNow;
        var reservation = existing ?? new Reservation
        {
            SessionId = session.Id,
            UserId = userId,
            ReservedAtUtc = now,
            Status = "Confirmed"
        };

        reservation.ReservedAtUtc = now;
        reservation.Status = "Confirmed";
        reservation.CancelledAtUtc = null;
        reservation.CancelledByUserId = null;
        reservation.AttendanceStatus = null;
        reservation.AttendanceMarkedByUserId = null;
        reservation.AttendanceMarkedAtUtc = null;
        reservation.ClientSubscriptionId = subscription?.Id;
        reservation.PartySize = request.PartySize;
        reservation.GuestFirstName = isGuest ? guestFirstName : null;
        reservation.GuestLastName = isGuest ? guestLastName : null;
        reservation.GuestEmail = isGuest ? guestEmail : null;

        if (existing is null)
            db.Reservations.Add(reservation);

        if (useCash)
        {
            db.Payments.Add(new Payment
            {
                Reservation = reservation,
                AmountCents = OneShotPriceCents * request.PartySize,
                Method = "Cash",
                Status = "Pending"
            });
        }

        await db.SaveChangesAsync(ct);

        var activityName = session.Activity.Name;
        if (!string.IsNullOrWhiteSpace(userId))
        {
            await notifications.CreateAsync(
                userId,
                "Réservation enregistrée",
                $"Votre réservation pour {activityName} a bien été enregistrée.",
                ct);
        }

        await notifications.CreateForManagersAsync(
            "Nouvelle réservation",
            $"Une réservation pour {activityName} vient d’être enregistrée.",
            ct);

        await transaction.CommitAsync(ct);

        if (!string.IsNullOrWhiteSpace(recipientEmail) && !string.IsNullOrWhiteSpace(recipientFirstName))
        {
            try
            {
                await emailService.SendReservationConfirmationAsync(new ReservationEmailDetails(
                    recipientEmail,
                    recipientFirstName,
                    activityName,
                    session.StartsAtUtc,
                    session.DurationMinutes,
                    request.PartySize,
                    useSubscription ? "Abonnement" : "Espèces",
                    useSubscription ? "Payé" : "En attente"),
                    ct);
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Unable to send confirmation email for reservation {ReservationId}.", reservation.Id);
            }
        }

        return new(CreateReservationError.None, new CreateReservationResponse(
            reservation.Id,
            session.Id,
            useSubscription ? "Subscription" : "Cash",
            useSubscription ? "Paid" : "Pending",
            useSubscription ? 0 : OneShotPriceCents * request.PartySize,
            subscription?.CreditsRemaining,
            request.PartySize));
    }
}
