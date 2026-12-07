namespace Kineline.Api.Data.DTOs;

public sealed record ActivityDto(
    int Id,
    string Name,
    bool IsActive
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
    bool IsActive,
    ICollection<ActivityScheduleDto> Schedules
    // ICollection<SubscriptionPlan> SubscriptionPlans
);