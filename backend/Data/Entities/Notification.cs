using Kineline.Api.Data;

namespace Kineline.Api.Data.Entities;

public sealed class Notification
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public required string Title { get; set; }
    public required string Message { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ReadAtUtc { get; set; }
    public ApplicationUser User { get; set; } = null!;
}
