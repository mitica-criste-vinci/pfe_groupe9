using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Features.Admin;

public interface IAdminStatisticsService
{
    Task<AdminStatisticsResponse> GetStatistics(
        DateOnly fromDate, DateOnly toDate, int? activityId, CancellationToken ct);
}
