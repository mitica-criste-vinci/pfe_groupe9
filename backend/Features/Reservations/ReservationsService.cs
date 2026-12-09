using System.Data;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.ClosurePeriods;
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
    internal static readonly TimeSpan BookingCutoff = TimeSpan.FromMinutes(30);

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
                || reservation.SessionStatus == SessionStatus.Cancelled;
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
                // Après la date limite, l'annulation reste possible mais la séance est décomptée.
                !sessionCancelled
                    && !reservationCancelled
                    && reservation.StartsAtUtc > now,
                now > deadline);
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
            || session.Status == SessionStatus.Cancelled)
            return new(CancelMineError.SessionCancelled);

        var now = DateTimeOffset.UtcNow;
        if (session.StartsAtUtc <= now)
            return new(CancelMineError.SessionAlreadyStarted);

        var deadline = CancellationPolicy.DeadlineFor(session.StartsAtUtc);
        var subscription = reservation.ClientSubscription;
        // Hors délai, la place est libérée pour les autres mais la séance reste décomptée.
        var creditLost = now > deadline && subscription is not null;

        reservation.CancelledAtUtc = now;
        reservation.CancelledByUserId = userId;
        reservation.Status = creditLost ? ReservationStatuses.LateCancelled : ReservationStatuses.Cancelled;

        foreach (var payment in reservation.Payments.Where(
            payment => payment.Status == PaymentStatuses.Pending))
        {
            payment.Status = PaymentStatuses.Cancelled;
        }

        await db.SaveChangesAsync(ct);

        if (subscription is not null && !creditLost)
        {
            var creditsBefore = subscription.CreditsRemaining;
            var expiresBefore = subscription.ExpiresAtUtc;
            await SubscriptionChain.Recalculate(db, userId, session.ActivityId, ct);
            if (subscription.CreditsRemaining != creditsBefore)
            {
                SubscriptionJournal.Record(
                    db,
                    subscription,
                    AdjustmentKinds.Credits,
                    creditsBefore,
                    expiresBefore,
                    AdjustmentReasons.ReservationCancelled,
                    $"Annulation par le client de la réservation n° {reservation.Id} ({reservation.PartySize} place(s)).",
                    userId);
            }
            await db.SaveChangesAsync(ct);
        }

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

        return new(CancelMineError.Cancelled, deadline, creditLost);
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

        // Un seul abonnement possible : celui que la chaîne attribuerait (toujours le plus ancien).
        List<ReservationSubscriptionOption> subscriptions = [];
        if (userId is not null)
        {
            var existingId = await db.Reservations
                .Where(r => r.SessionId == session.Id && r.UserId == userId)
                .Select(r => (int?)r.Id)
                .FirstOrDefaultAsync(ct);
            var probe = await SubscriptionChain.Probe(
                db, userId, session.ActivityId, session.StartsAtUtc, 1, existingId, ct);
            if (probe is not null)
                subscriptions.Add(new ReservationSubscriptionOption(
                    probe.SubscriptionId, probe.PlanName, probe.CreditsRemaining, probe.ExpiresAtUtc));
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

    internal static async Task<CreateReservationError> CheckAvailability(ApplicationDbContext db, Session session, CancellationToken ct)
    {
        if (await db.ClosurePeriods.AnyAsync(period =>
                session.StartsAtUtc >= period.StartsAtUtc
                && session.StartsAtUtc < period.EndsAtUtc
                && (period.ActivityIds == null || period.ActivityIds.Length == 0 || period.ActivityIds.Contains(session.ActivityId)), ct))
            return CreateReservationError.ClosurePeriod;
        if (BelgianPublicHolidays.IsHoliday(session.StartsAtUtc))
            return CreateReservationError.ClosurePeriod;

        if (session.CancellationReason is not null
            || session.Status != SessionStatus.Scheduled)
            return CreateReservationError.SessionUnavailable;

        if (session.StartsAtUtc <= DateTimeOffset.UtcNow.Add(BookingCutoff))
            return CreateReservationError.BookingClosed;

        return CreateReservationError.None;
    }

    public async Task<CreateReservationResult> Create(CreateReservationRequest request, string? userId, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await Book(request, userId, null, ct);
            }
            catch (Exception ex) when (attempt < 2 && ex.GetBaseException() is Npgsql.PostgresException
                { SqlState: Npgsql.PostgresErrorCodes.SerializationFailure or Npgsql.PostgresErrorCodes.UniqueViolation })
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    internal async Task<bool> PromoteNext(int sessionId, CancellationToken ct)
    {
        var entry = await db.WaitlistEntries.AsNoTracking()
            .Where(e => e.SessionId == sessionId && e.Status == WaitlistEntryStatus.Registered)
            .OrderBy(e => e.CreatedAtUtc).ThenBy(e => e.Id).FirstOrDefaultAsync(ct);
        if (entry is null) return false;

        var result = await Book(new CreateReservationRequest
        {
            SessionId = sessionId, PartySize = entry.PartySize, PaymentMethod = entry.PaymentMethod
        }, entry.UserId, entry, ct);
        if (result.Error == CreateReservationError.None) return true;
        if (result.Error == CreateReservationError.SessionFull) return false;

        return await db.WaitlistEntries.Where(e => e.Id == entry.Id && e.Status == WaitlistEntryStatus.Registered
                && e.CreatedAtUtc == entry.CreatedAtUtc)
            .ExecuteUpdateAsync(set => set.SetProperty(e => e.Status, WaitlistEntryStatus.Failed), ct) == 1;
    }

    private async Task<CreateReservationResult> Book(
        CreateReservationRequest request, string? userId, WaitlistEntry? candidate, CancellationToken ct)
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

        var head = await db.WaitlistEntries.Where(e => e.SessionId == session.Id && e.Status == WaitlistEntryStatus.Registered)
            .OrderBy(e => e.CreatedAtUtc).ThenBy(e => e.Id).FirstOrDefaultAsync(ct);
        if (candidate is not null && (head?.Id != candidate.Id || head.CreatedAtUtc != candidate.CreatedAtUtc))
            return new(CreateReservationError.SessionFull);

        var availability = await CheckAvailability(db, session, ct);
        if (availability != CreateReservationError.None) return new(availability);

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
        if ((head is not null && candidate is null) || reservedCount + request.PartySize > session.Capacity)
            return new(CreateReservationError.SessionFull);

        // L'abonnement est choisi par la chaîne (toujours le plus ancien qui a encore un crédit),
        // pas par le client : request.ClientSubscriptionId est ignoré.
        int? subscriptionId = null;
        if (useSubscription)
        {
            var probe = await SubscriptionChain.Probe(
                db, userId!, session.ActivityId, session.StartsAtUtc, request.PartySize, existing?.Id, ct);
            if (probe is null)
                return new(CreateReservationError.NoValidSubscription);
            subscriptionId = probe.SubscriptionId;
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
        reservation.ClientSubscriptionId = subscriptionId;
        reservation.PartySize = request.PartySize;
        reservation.GuestFirstName = isGuest ? guestFirstName : null;
        reservation.GuestLastName = isGuest ? guestLastName : null;
        reservation.GuestEmail = isGuest ? guestEmail : null;

        if (candidate is not null) head!.Status = WaitlistEntryStatus.Accepted;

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

        int? creditsRemaining = null;
        if (useSubscription)
        {
            await SubscriptionChain.Recalculate(db, userId!, session.ActivityId, ct);
            await db.SaveChangesAsync(ct);
            creditsRemaining = db.ClientSubscriptions.Local
                .FirstOrDefault(candidate => candidate.Id == reservation.ClientSubscriptionId)?.CreditsRemaining;
        }

        var activityName = session.Activity.Name;
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var title = "Réservation enregistrée";
            var message = $"Votre réservation pour {activityName} a bien été enregistrée.";
            if (candidate is not null)
            {
                title = "Liste d’attente · réservation confirmée";
                var places = request.PartySize == 1 ? "Une place s’est libérée" : $"{request.PartySize} places se sont libérées";
                message = $"{places} pour {activityName} le {CancellationPolicy.FormatLocal(session.StartsAtUtc)}. Votre réservation est confirmée.";
            }
            await notifications.CreateAsync(userId, title, message, ct);
        }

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
            creditsRemaining,
            request.PartySize));
    }
}
