using System.Text.Json.Serialization;

namespace Kineline.Api.Data.Entities;

[JsonConverter(typeof(JsonStringEnumConverter<WaitlistEntryStatus>))]
public enum WaitlistEntryStatus
{
    Registered,
    Accepted,
    Canceled,
    Failed
}

public sealed class WaitlistEntry
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public required string UserId { get; set; }
    public int PartySize { get; set; } = 1;
    public string PaymentMethod { get; set; } = "Cash";
    public DateTimeOffset CreatedAtUtc { get; set; }
    public required WaitlistEntryStatus Status { get; set; }
    public Session Session { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}