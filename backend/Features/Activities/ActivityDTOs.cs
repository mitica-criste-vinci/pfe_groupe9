namespace Kineline.Api.Data.DTOs;

public sealed record ActivityDto(
    int Id,
    string Name,
    string Slug,
    string Summary,
    string Description,
    bool IsActive,
    DateOnly? StartsOn = null,
    PresentationDto? Presentation = null
);

public sealed record ActivityScheduleDto(
    int Id,
    int ActivityId,
    DayOfWeek DayOfWeek,
    TimeOnly LocalStartTime,
    int DurationInMinutes,
    int Capacity,
    string? CoachName
);

public sealed record ActivityFullDto(
    int Id,
    string Name,
    string Slug,
    string Summary,
    string Description,
    bool IsActive,
    ICollection<ActivityScheduleDto> Schedules,
    DateOnly? StartsOn = null,
    PresentationDto? Presentation = null
);
