namespace Kineline.Api.Data.Entities;

public sealed class ClosurePeriod
{
    public int Id { get; set; }
    public DateTimeOffset StartsAtUtc { get; set; }
    public DateTimeOffset EndsAtUtc { get; set; }
    public required string Reason { get; set; }
    public int[]? ActivityIds { get; set; }
}