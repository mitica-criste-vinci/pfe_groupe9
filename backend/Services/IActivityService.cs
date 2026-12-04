using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface IActivityService
{
    Task<IReadOnlyList<ActivityResponse>> GetActivities(CancellationToken ct);

    Task<IReadOnlyList<ActivityScheduleResponse>> GetActivitySchedules(int? activityId, CancellationToken ct);
}