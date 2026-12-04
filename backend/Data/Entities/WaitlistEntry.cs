using Kineline.Api.Data;

namespace Kineline.Api.Data.Entities;

public sealed class WaitlistEntry
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public required string UserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public required string Status { get; set; }
    public Session Session { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}
