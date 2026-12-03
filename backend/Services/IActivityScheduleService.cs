using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface IActivityScheduleService
{
    Task<IReadOnlyList<ActivityScheduleResponse>> GetActivitySchedules(int? activityId, CancellationToken ct);
}