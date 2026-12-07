namespace Kineline.Api.Data.Entities;

public class ActivitySchedule
{
    public int Id { get; set; }
    public int ActivityId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly LocalStartTime { get; set; }

    // Defaults -- will apply by default when generating new sessions
    public int DurationMinutes { get; set; }
    public int Capacity { get; set; }
    public string? CoachName { get; set; }
}