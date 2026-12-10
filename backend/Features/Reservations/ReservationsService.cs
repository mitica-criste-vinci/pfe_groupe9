using System.Data;
using Kineline.Api.Configuration;
using Kineline.Api.Data;
using Kineline.Api.Data.DTOs;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.ClosurePeriods;
using Kineline.Api.Features.Notifications;
using Kineline.Api.Features.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Kineline.Api.Services;

public sealed class ReservationsService(
    ApplicationDbContext db,
    INotificationService notifications,
    IEmailService emailService,
    IPaymentProvider paymentProvider,
    IOptions<PaymentOptions> paymentOptions,
    ILogger<ReservationsService> logger) : IReservationsService
{
    private static readonly TimeZoneInfo Brussels = TimeZoneInfo.FindSystemTimeZoneById("Europe/Brussels");

    // The prototype uses the one-shot price shown in the project mock-up: 17 €.
    private const int OneShotPriceCents = 1700;
    internal static readonly TimeSpan BookingCutoff = TimeSpan.FromMinutes(30);

    public async Task<IReadOnlyList<MyReservationResponse>> GetMine(
        string userId, CancellationToken ct)
    {
        await PendingInvitations.Release(db, ct, userId: userId);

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
                reservation.InvitedCount,
                CheckoutSessionId = reservation.Payments
                    .Where(payment => payment.Status == PaymentStatuses.Pending
                        && payment.ProviderSessionId != null
                        && payment.ExpiresAtUtc > now)
                    .OrderByDescending(payment => payment.Id)
                    .Select(payment => payment.ProviderSessionId)
                    .FirstOrDefault(),
                UsesSubscription = reservation.ClientSubscriptionId != null,
                // Places payées à l’unité (séance sans abonnement, invités) : non remboursables si le client annule.
                PaidUnitCents = reservation.Payments
                    .Where(payment => payment.Status == PaymentStatuses.Paid)
                    .Sum(payment => (int?)payment.AmountCents) ?? 0,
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
                now > deadline,
                reservation.InvitedCount,
                reservation.CheckoutSessionId is null ? null : CheckoutUrl(reservation.CheckoutSessionId),
                reservation.PaidUnitCents);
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
        await PendingInvitations.Release(db, ct, sessionId: sessionId);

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
        string? subscriptionIssue = null;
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
            else
                subscriptionIssue = await DescribeMissingSubscription(
                    userId, session.ActivityId, session.ActivityName, session.StartsAtUtc, ct);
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
            subscriptions,
            subscriptionIssue);
    }

    /// <summary>
    /// Pourquoi aucun abonnement du client ne peut payer cette séance : pas d’abonnement pour
    /// l’activité, abonnement expiré (ou expiré à la date de la séance), pas encore commencé, ou
    /// plus de séance disponible.
    /// </summary>
    private async Task<string> DescribeMissingSubscription(
        string userId, int activityId, string activityName, DateTimeOffset sessionStart, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var covering = await db.ClientSubscriptions
            .AsNoTracking()
            .Where(subscription => subscription.UserId == userId
                && subscription.Status == SubscriptionStatuses.Active
                && (subscription.SubscriptionPlan.ActivityId == activityId
                    || subscription.SubscriptionPlan.SecondaryActivityId == activityId))
            .OrderByDescending(subscription => subscription.ExpiresAtUtc)
            .Select(subscription => new { subscription.StartsAtUtc, subscription.ExpiresAtUtc })
            .ToListAsync(ct);

        if (covering.Count == 0)
            return $"Vous n’avez pas d’abonnement {activityName}.";

        var latest = covering[0];
        if (latest.ExpiresAtUtc <= now)
            return $"Votre abonnement {activityName} n’est plus valide : il a expiré le {FormatDate(latest.ExpiresAtUtc)}.";
        if (latest.ExpiresAtUtc < sessionStart)
            return $"Votre abonnement {activityName} ne sera plus valide à cette date : il expire le {FormatDate(latest.ExpiresAtUtc)}.";
        if (covering.All(subscription => subscription.StartsAtUtc > sessionStart))
            return $"Votre abonnement {activityName} ne commence que le {FormatDate(covering.Min(subscription => subscription.StartsAtUtc))}.";

        return $"Votre abonnement {activityName} n’a plus de séance disponible.";
    }

    private static string FormatDate(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, Brussels).ToString("dd'/'MM'/'yyyy");

    private string CheckoutUrl(string sessionId) =>
        $"{paymentOptions.Value.PublicAppUrl.TrimEnd('/')}/paiement/{sessionId}";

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
        // Le client connecté réserve sa place avec son abonnement ; ses invités sont payés en ligne.
        var invited = request.InvitedCount;
        if (invited is < 0 or > 15)
            return new(CreateReservationError.InvalidPartySize);
        var partySize = invited > 0 ? 1 + invited : request.PartySize;
        if (partySize is < 1 or > 16)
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
        // Sans abonnement : le client connecté réserve et paie sa séance à l’unité en ligne
        // (ses invités éventuels aussi). La place est gardée le temps du paiement.
        var useOnline = string.Equals(
            request.PaymentMethod, PaymentMethods.Online, StringComparison.OrdinalIgnoreCase);
        if (!useSubscription && !useCash && !useOnline)
            return new(CreateReservationError.InvalidPaymentMethod);
        if (isGuest && useSubscription)
            return new(CreateReservationError.NoValidSubscription);
        if (useOnline && (isGuest || candidate is not null))
            return new(CreateReservationError.InvalidPaymentMethod);
        if (invited > 0 && (isGuest || useCash || candidate is not null))
            return new(CreateReservationError.InvitationsRequireSubscription);

        // Places gardées pour des invités qui n’ont pas été payés à temps : libérées d’abord.
        if (candidate is null)
            await PendingInvitations.Release(db, ct, sessionId: request.SessionId);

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
        if ((head is not null && candidate is null) || reservedCount + partySize > session.Capacity)
            return new(CreateReservationError.SessionFull);

        // L'abonnement est choisi par la chaîne (toujours le plus ancien qui a encore un crédit),
        // pas par le client : request.ClientSubscriptionId est ignoré.
        int? subscriptionId = null;
        if (useSubscription)
        {
            var probe = await SubscriptionChain.Probe(
                db, userId!, session.ActivityId, session.StartsAtUtc, partySize - invited, existing?.Id, ct);
            if (probe is null)
                return new(CreateReservationError.NoValidSubscription, Message: await DescribeMissingSubscription(
                    userId!, session.ActivityId, session.Activity.Name, session.StartsAtUtc, ct));
            subscriptionId = probe.SubscriptionId;
        }

        var now = DateTimeOffset.UtcNow;
        var reservation = existing ?? new Reservation
        {
            SessionId = session.Id,
            UserId = userId,
            ReservedAtUtc = now,
            Status = ReservationStatuses.Confirmed
        };

        reservation.ReservedAtUtc = now;
        reservation.Status = invited > 0 || useOnline ? ReservationStatuses.PendingPayment : ReservationStatuses.Confirmed;
        reservation.CancelledAtUtc = null;
        reservation.CancelledByUserId = null;
        reservation.AttendanceStatus = null;
        reservation.AttendanceMarkedByUserId = null;
        reservation.AttendanceMarkedAtUtc = null;
        reservation.ClientSubscriptionId = subscriptionId;
        reservation.PartySize = partySize;
        reservation.InvitedCount = invited;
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
                AmountCents = OneShotPriceCents * partySize,
                Method = "Cash",
                Status = "Pending"
            });
        }

        // Paiement en ligne à l’unité : les invités d’un abonné, ou toutes les places d’un client
        // sans abonnement. Les places restent gardées jusqu’à l’expiration de la page de paiement
        // (au plus tard à la fermeture des inscriptions), puis sont libérées si rien n’a été payé.
        ProviderCheckout? invitationCheckout = null;
        var paidOnline = useOnline ? partySize : invited;
        if (paidOnline > 0)
        {
            var expiresAt = now.AddMinutes(paymentOptions.Value.CheckoutLifetimeMinutes);
            var bookingCloses = session.StartsAtUtc - BookingCutoff;
            if (bookingCloses < expiresAt) expiresAt = bookingCloses;

            var invitationPayment = new Payment
            {
                Reservation = reservation,
                UserId = userId,
                AmountCents = OneShotPriceCents * paidOnline,
                Method = PaymentMethods.Online,
                Status = PaymentStatuses.Pending,
                CreatedAtUtc = now,
                ExpiresAtUtc = expiresAt
            };
            invitationCheckout = paymentProvider.CreateCheckout(invitationPayment);
            invitationPayment.ProviderSessionId = invitationCheckout.SessionId;
            db.Payments.Add(invitationPayment);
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
        // Avec des invités, la confirmation (notification et e-mail) part une fois le paiement reçu.
        if (!string.IsNullOrWhiteSpace(userId) && invitationCheckout is null)
        {
            var title = "Réservation enregistrée";
            var message = $"Votre réservation pour {activityName} a bien été enregistrée.";
            if (candidate is not null)
            {
                title = "Liste d’attente · réservation confirmée";
                var places = partySize == 1 ? "Une place s’est libérée" : $"{partySize} places se sont libérées";
                message = $"{places} pour {activityName} le {CancellationPolicy.FormatLocal(session.StartsAtUtc)}. Votre réservation est confirmée.";
            }
            await notifications.CreateAsync(userId, title, message, ct);
        }

        await transaction.CommitAsync(ct);

        if (invitationCheckout is null
            && !string.IsNullOrWhiteSpace(recipientEmail) && !string.IsNullOrWhiteSpace(recipientFirstName))
        {
            try
            {
                await emailService.SendReservationConfirmationAsync(new ReservationEmailDetails(
                    recipientEmail,
                    recipientFirstName,
                    activityName,
                    session.StartsAtUtc,
                    session.DurationMinutes,
                    partySize,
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
            useSubscription ? "Subscription" : useOnline ? PaymentMethods.Online : "Cash",
            useSubscription && invitationCheckout is null ? "Paid" : "Pending",
            useSubscription ? OneShotPriceCents * invited : OneShotPriceCents * partySize,
            creditsRemaining,
            partySize,
            invited,
            invitationCheckout?.Url,
            invitationCheckout?.SessionId));
    }
}
