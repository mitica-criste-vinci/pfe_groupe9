using System.Data;
using Kineline.Api.Data;
using Kineline.Api.Data.Entities;
using Kineline.Api.Features.Notifications;
using Kineline.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Kineline.Api.Features.SubscriptionExtensions;

public sealed class SubscriptionExtensionRequestsService(
    ApplicationDbContext db,
    INotificationService notifications,
    ILogger<SubscriptionExtensionRequestsService> logger)
    : ISubscriptionExtensionRequestsService
{
    private const int MaxCertificateBytes = 5 * 1024 * 1024;
    private const int MaxExtensionDays = 365;

    public async Task<IReadOnlyList<ClientExtensionRequestDto>> GetMine(string userId, CancellationToken ct)
    {
        return await db.SubscriptionExtensionRequests
            .Where(request => request.ClientSubscription.UserId == userId)
            .OrderByDescending(request => request.CreatedAtUtc)
            .Select(request => new ClientExtensionRequestDto(
                request.Id,
                request.ClientSubscriptionId,
                request.ClientSubscription.SubscriptionPlan.Name,
                request.ClientSubscription.SubscriptionPlan.SecondaryActivity != null
                    ? request.ClientSubscription.SubscriptionPlan.Activity.Name + " + " + request.ClientSubscription.SubscriptionPlan.SecondaryActivity.Name
                    : request.ClientSubscription.SubscriptionPlan.Activity.Name,
                request.Category,
                request.StartsOn,
                request.EndsOn,
                request.ClientComment,
                request.Status,
                request.CreatedAtUtc,
                request.RejectionReason))
            .ToListAsync(ct);
    }

    public async Task<CreateExtensionRequestResult> Create(
        int subscriptionId, string userId, CreateExtensionRequest request, CancellationToken ct)
    {
        if (request.Category is not ExtensionRequestCategories.MedicalCertificate and not ExtensionRequestCategories.Other)
            return CreateExtensionRequestResult.InvalidCategory;
        if (request.StartsOn is null || request.EndsOn is null
            || request.StartsOn > request.EndsOn
            || request.EndsOn.Value.DayNumber - request.StartsOn.Value.DayNumber + 1 > MaxExtensionDays)
            return CreateExtensionRequestResult.InvalidDateRange;
        if (request.Category == ExtensionRequestCategories.MedicalCertificate && request.Certificate is null)
            return CreateExtensionRequestResult.CertificateRequired;
        if (request.Category == ExtensionRequestCategories.Other && request.Certificate is not null)
            return CreateExtensionRequestResult.CertificateNotAllowed;

        var subscription = await db.ClientSubscriptions
            .SingleOrDefaultAsync(candidate => candidate.Id == subscriptionId && candidate.UserId == userId, ct);
        if (subscription is null) return CreateExtensionRequestResult.SubscriptionNotFound;
        if (subscription.ExpiresAtUtc > DateTimeOffset.UtcNow && subscription.CreditsRemaining <= 0)
            return CreateExtensionRequestResult.SubscriptionNotEligible;

        if (await db.SubscriptionExtensionRequests.AnyAsync(existing =>
                existing.ClientSubscriptionId == subscriptionId
                && existing.Status == ExtensionRequestStatuses.Pending, ct))
            return CreateExtensionRequestResult.RequestAlreadyPending;

        byte[]? certificateBytes = null;
        string? certificateFileName = null;
        if (request.Certificate is { } certificate)
        {
            if (certificate.Length is <= 0 or > MaxCertificateBytes
                || !string.Equals(Path.GetExtension(certificate.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
                return CreateExtensionRequestResult.InvalidCertificate;

            certificateBytes = new byte[certificate.Length];
            await using var stream = certificate.OpenReadStream();
            var read = 0;
            while (read < certificateBytes.Length)
            {
                var count = await stream.ReadAsync(certificateBytes.AsMemory(read), ct);
                if (count == 0) break;
                read += count;
            }
            if (read != certificateBytes.Length
                || certificateBytes.Length < 5
                || !certificateBytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
                return CreateExtensionRequestResult.InvalidCertificate;

            certificateFileName = Path.GetFileName(certificate.FileName);
        }

        db.SubscriptionExtensionRequests.Add(new SubscriptionExtensionRequest
        {
            ClientSubscriptionId = subscriptionId,
            Category = request.Category,
            StartsOn = request.StartsOn.Value,
            EndsOn = request.EndsOn.Value,
            ClientComment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CertificatePdf = certificateBytes,
            CertificateFileName = certificateFileName,
            Status = ExtensionRequestStatuses.Pending,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (IsPendingRequestUniqueViolation(exception))
        {
            return CreateExtensionRequestResult.RequestAlreadyPending;
        }

        return CreateExtensionRequestResult.Created;
    }

    public async Task<IReadOnlyList<PendingExtensionRequestDto>> GetPending(CancellationToken ct)
    {
        var rows = await db.SubscriptionExtensionRequests
            .Where(request => request.Status == ExtensionRequestStatuses.Pending)
            .OrderBy(request => request.CreatedAtUtc)
            .Select(request => new
            {
                request.Id,
                SubscriptionId = request.ClientSubscriptionId,
                ClientUserId = request.ClientSubscription.UserId,
                ClientName = request.ClientSubscription.User.FirstName + " " + request.ClientSubscription.User.LastName,
                ClientEmail = request.ClientSubscription.User.Email ?? "",
                PlanName = request.ClientSubscription.SubscriptionPlan.Name,
                ActivityName = request.ClientSubscription.SubscriptionPlan.SecondaryActivity != null
                    ? request.ClientSubscription.SubscriptionPlan.Activity.Name + " + " + request.ClientSubscription.SubscriptionPlan.SecondaryActivity.Name
                    : request.ClientSubscription.SubscriptionPlan.Activity.Name,
                request.Category,
                request.StartsOn,
                request.EndsOn,
                request.ClientComment,
                request.CertificateFileName,
                request.CreatedAtUtc,
                CurrentExpiresAtUtc = request.ClientSubscription.ExpiresAtUtc
            })
            .ToListAsync(ct);
        return rows.Select(request => new PendingExtensionRequestDto(
            request.Id,
            request.SubscriptionId,
            request.ClientUserId,
            request.ClientName,
            request.ClientEmail,
            request.PlanName,
            request.ActivityName,
            request.Category,
            request.StartsOn,
            request.EndsOn,
            request.EndsOn.DayNumber - request.StartsOn.DayNumber + 1,
            request.ClientComment,
            request.CertificateFileName,
            request.CreatedAtUtc,
            request.CurrentExpiresAtUtc)).ToList();
    }

    public Task<ExtensionCertificate?> GetCertificate(int requestId, CancellationToken ct) =>
        db.SubscriptionExtensionRequests
            .Where(request => request.Id == requestId
                && request.Category == ExtensionRequestCategories.MedicalCertificate
                && request.CertificatePdf != null)
            .Select(request => new ExtensionCertificate(
                request.CertificatePdf!,
                request.CertificateFileName ?? $"certificat-{request.Id}.pdf"))
            .SingleOrDefaultAsync(ct);

    public async Task<ReviewExtensionRequestResult> Approve(
        int requestId, string managerId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        var reviewedAt = DateTimeOffset.UtcNow;
        var claimed = await db.SubscriptionExtensionRequests
            .Where(candidate => candidate.Id == requestId
                && candidate.Status == ExtensionRequestStatuses.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(candidate => candidate.Status, ExtensionRequestStatuses.Approved)
                .SetProperty(candidate => candidate.ReviewedByUserId, managerId)
                .SetProperty(candidate => candidate.ReviewedAtUtc, reviewedAt), ct);
        if (claimed == 0) return await ReviewStatus(requestId, ct);

        var request = await db.SubscriptionExtensionRequests
            .Include(candidate => candidate.ClientSubscription)
                .ThenInclude(subscription => subscription.SubscriptionPlan)
                    .ThenInclude(plan => plan.Activity)
            .SingleAsync(candidate => candidate.Id == requestId, ct);

        var days = request.EndsOn.DayNumber - request.StartsOn.DayNumber + 1;
        var expiresBefore = request.ClientSubscription.ExpiresAtUtc;
        request.ClientSubscription.ExpiresAtUtc = expiresBefore.AddDays(days);

        SubscriptionJournal.Record(
            db,
            request.ClientSubscription,
            AdjustmentKinds.Extension,
            request.ClientSubscription.CreditsRemaining,
            expiresBefore,
            request.Category == ExtensionRequestCategories.MedicalCertificate
                ? AdjustmentReasons.MedicalCertificate
                : AdjustmentReasons.Other,
            BuildApprovalComment(request),
            managerId);

        await db.SaveChangesAsync(ct);
        await SubscriptionChain.Recalculate(db, request.ClientSubscriptionId, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var subscription = request.ClientSubscription;
        var newEnd = CancellationPolicy.LocalDate(subscription.ExpiresAtUtc).ToString("dd'/'MM'/'yyyy");
        await NotifyClientSafelyAsync(
            subscription.UserId,
            "Prolongation acceptée",
            $"Votre demande de prolongation a été acceptée : votre abonnement {subscription.SubscriptionPlan.Activity.Name} " +
            $"est prolongé de {days} jours (jusqu’au {newEnd}).",
            ct);
        return ReviewExtensionRequestResult.Reviewed;
    }

    public async Task<ReviewExtensionRequestResult> Reject(
        int requestId, string managerId, string reason, CancellationToken ct)
    {
        var reviewedAt = DateTimeOffset.UtcNow;
        var reviewed = await db.SubscriptionExtensionRequests
            .Where(candidate => candidate.Id == requestId
                && candidate.Status == ExtensionRequestStatuses.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(candidate => candidate.Status, ExtensionRequestStatuses.Rejected)
                .SetProperty(candidate => candidate.ReviewedByUserId, managerId)
                .SetProperty(candidate => candidate.ReviewedAtUtc, reviewedAt)
                .SetProperty(candidate => candidate.RejectionReason, reason.Trim()), ct);
        if (reviewed == 0) return await ReviewStatus(requestId, ct);

        var userId = await db.SubscriptionExtensionRequests
            .Where(request => request.Id == requestId)
            .Select(request => request.ClientSubscription.UserId)
            .SingleAsync(ct);
        var motive = reason.Trim();
        await NotifyClientSafelyAsync(
            userId,
            "Prolongation refusée",
            $"Votre demande de prolongation a été refusée. Motif : {motive}"
                + (motive.EndsWith('.') || motive.EndsWith('!') || motive.EndsWith('?') ? "" : "."),
            ct);
        return ReviewExtensionRequestResult.Reviewed;
    }

    private async Task NotifyClientSafelyAsync(string userId, string title, string message, CancellationToken ct)
    {
        try
        {
            await notifications.CreateAsync(userId, title, message, ct);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Unable to notify user {UserId} about an extension request.", userId);
        }
    }

    private async Task<ReviewExtensionRequestResult> ReviewStatus(int requestId, CancellationToken ct) =>
        await db.SubscriptionExtensionRequests.AnyAsync(request => request.Id == requestId, ct)
            ? ReviewExtensionRequestResult.NotPending
            : ReviewExtensionRequestResult.NotFound;

    private static bool IsPendingRequestUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is Npgsql.PostgresException
        {
            SqlState: Npgsql.PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_SubscriptionExtensionRequest_ClientSubscriptionId_Status"
        };

    private static string BuildApprovalComment(SubscriptionExtensionRequest request)
    {
        var category = request.Category == ExtensionRequestCategories.MedicalCertificate
            ? "certificat médical"
            : "autre motif";
        var comment = $"Demande n° {request.Id} approuvée ({category}), période {request.StartsOn:dd/MM/yyyy}–{request.EndsOn:dd/MM/yyyy}.";
        return string.IsNullOrWhiteSpace(request.ClientComment)
            ? comment
            : $"{comment} Motif : {request.ClientComment.Trim()}";
    }
}
