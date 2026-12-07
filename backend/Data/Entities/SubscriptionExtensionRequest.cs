namespace Kineline.Api.Data.Entities;

public sealed class SubscriptionExtensionRequest
{
    public int Id { get; set; }
    public int ClientSubscriptionId { get; set; }
    public required string Category { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }
    public string? ClientComment { get; set; }
    public byte[]? CertificatePdf { get; set; }
    public string? CertificateFileName { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public string? ReviewedByUserId { get; set; }
    public DateTimeOffset? ReviewedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public ClientSubscription ClientSubscription { get; set; } = null!;
    public ApplicationUser? ReviewedByUser { get; set; }
}
