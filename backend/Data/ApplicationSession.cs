namespace Kineline.Api.Data;

public class ApplicationSession
{
    public int Id { get; set; }
    public required DateTime StartsAtUtc { get; set; }
    public required int ActivityId { get; set; }
    public ApplicationActivity Activity { get; set; } = null!;
}