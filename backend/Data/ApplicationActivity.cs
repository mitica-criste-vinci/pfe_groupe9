namespace Kineline.Api.Data;

public class ApplicationActivity
{
    public int Id { get; set; }
    public string? Code { get; set; }
    public required string Name { get; set; }
    public required int DurationInMinutes { get; set; }
    public int Capacity { get; set; }
}