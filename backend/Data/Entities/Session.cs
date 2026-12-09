using System.Text.Json.Serialization;

namespace Kineline.Api.Data.Entities;

[JsonConverter(typeof(JsonStringEnumConverter<SessionStatus>))]
public enum SessionStatus
{
    Scheduled,
    Closed,
    Cancelled
}

public sealed class Session
{
    public int Id { get; set; }
    public int ActivityId { get; set; }
    public string? CoachName { get; set; }
    public DateTimeOffset StartsAtUtc { get; set; }
    public int DurationMinutes { get; set; }
    public int Capacity { get; set; }
    public required SessionStatus Status { get; set; }
    public string? CancellationReason { get; set; }
    public Activity Activity { get; set; } = null!;
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<WaitlistEntry> WaitlistEntries { get; set; } = new List<WaitlistEntry>();
}