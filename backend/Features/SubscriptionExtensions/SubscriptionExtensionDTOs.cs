using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Kineline.Api.Features.SubscriptionExtensions;

public static class ExtensionRequestCategories
{
    public const string MedicalCertificate = "MedicalCertificate";
    public const string Other = "Other";
}

public static class ExtensionRequestStatuses
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}

public sealed class CreateExtensionRequest
{
    [Required]
    public string Category { get; init; } = "";

    [Required]
    public DateOnly? StartsOn { get; init; }

    [Required]
    public DateOnly? EndsOn { get; init; }

    [StringLength(500)]
    public string? Comment { get; init; }

    public IFormFile? Certificate { get; init; }
}

public sealed class RejectExtensionRequest
{
    [Required, StringLength(500, MinimumLength = 1)]
    public string Reason { get; init; } = "";
}

public sealed record ClientExtensionRequestDto(
    int Id,
    int SubscriptionId,
    string PlanName,
    string ActivityName,
    string Category,
    DateOnly StartsOn,
    DateOnly EndsOn,
    string? Comment,
    string Status,
    DateTimeOffset CreatedAtUtc,
    string? RejectionReason);

public sealed record PendingExtensionRequestDto(
    int Id,
    int SubscriptionId,
    string ClientUserId,
    string ClientName,
    string ClientEmail,
    string PlanName,
    string ActivityName,
    string Category,
    DateOnly StartsOn,
    DateOnly EndsOn,
    int DaysRequested,
    string? Comment,
    string? CertificateFileName,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset CurrentExpiresAtUtc);

public sealed record ExtensionCertificate(byte[] Content, string FileName);

public enum CreateExtensionRequestResult
{
    Created,
    SubscriptionNotFound,
    SubscriptionNotEligible,
    InvalidCategory,
    InvalidDateRange,
    CertificateRequired,
    CertificateNotAllowed,
    InvalidCertificate,
    RequestAlreadyPending
}

public enum ReviewExtensionRequestResult
{
    Reviewed,
    NotFound,
    NotPending
}
