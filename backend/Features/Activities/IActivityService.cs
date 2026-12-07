using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface IActivityService
{
    Task<IReadOnlyList<ActivityDto>> GetActivities(CancellationToken ct);

    Task<ActivityFullDto?> GetFullActivityById(int id, CancellationToken ct);
}