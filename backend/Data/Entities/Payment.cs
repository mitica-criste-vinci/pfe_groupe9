using Kineline.Api.Data;

namespace Kineline.Api.Data.Entities;

public sealed class Payment
{
    public int Id { get; set; }
    public int? ReservationId { get; set; }
    public int? ClientSubscriptionId { get; set; }
    public int AmountCents { get; set; }
    public required string Method { get; set; }
    public required string Status { get; set; }
    public DateTimeOffset? PaidAtUtc { get; set; }
    public string? RecordedByUserId { get; set; }
    public Reservation? Reservation { get; set; }
    public ClientSubscription? ClientSubscription { get; set; }
    public ApplicationUser? RecordedByUser { get; set; }
}
