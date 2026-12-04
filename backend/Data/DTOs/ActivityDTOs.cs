namespace Kineline.Api.Data.DTOs;

public sealed record ActivityResponse(
    int Id,
    string Name,
    bool IsActive
);

public sealed record ActivityScheduleResponse(
    int Id,
    int ActivityId,
    DayOfWeek DayOfWeek,
    TimeOnly LocalStartTime,
    int DurationInMinutes,
    int Capacity,
    string? CoachName
);