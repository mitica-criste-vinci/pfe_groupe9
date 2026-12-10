using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Features.Admin;

public interface IAdminStatisticsService
{
    Task<AdminStatisticsResponse> GetStatistics(
        DateOnly fromDate, DateOnly toDate, int? activityId, CancellationToken ct);

    /// <summary>Statistiques d'un client sur toute son histoire ; null s'il n'existe pas.</summary>
    Task<ClientStatisticsResponse?> GetClientStatistics(string userId, CancellationToken ct);
}
