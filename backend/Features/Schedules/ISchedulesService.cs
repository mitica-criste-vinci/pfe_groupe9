using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Features.ActivitySchedules;

public interface ISchedulesService
{
    Task<IReadOnlyList<ActivityScheduleDto>> GetActivitySchedules(int? activityId, CancellationToken ct);
}