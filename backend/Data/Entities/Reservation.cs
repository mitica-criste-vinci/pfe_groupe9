using Kineline.Api.Data;

namespace Kineline.Api.Data.Entities;

public sealed class Reservation
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public required string UserId { get; set; }
    public int? ClientSubscriptionId { get; set; }
    public DateTimeOffset ReservedAtUtc { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }
    public string? CancelledByUserId { get; set; }
    public string? AttendanceStatus { get; set; }
    public string? AttendanceMarkedByUserId { get; set; }
    public DateTimeOffset? AttendanceMarkedAtUtc { get; set; }
    public Session Session { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
    public ApplicationUser? CancelledByUser { get; set; }
    public ApplicationUser? AttendanceMarkedByUser { get; set; }
    public ClientSubscription? ClientSubscription { get; set; }
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
