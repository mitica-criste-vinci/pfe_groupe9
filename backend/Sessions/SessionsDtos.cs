namespace Kineline.Api.Sessions;

public sealed class SessionFilters
{
    public DateOnly? Date { get; set; }
    public string? Activity { get; set; }
}

public sealed class UpdateActivityRequest
{
    public int? Capacity { get; set; }
    public int? DurationInMinutes { get; set; }
}

public sealed record ActivityResponse(string Code, string Name, int Capacity, int DurationInMinutes);
