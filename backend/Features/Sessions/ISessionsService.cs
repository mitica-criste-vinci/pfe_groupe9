using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface ISessionsService
{
    Task<IReadOnlyList<SessionResponse>> GetSessions(
        SessionFilters filters,
        CancellationToken ct);

    Task<SessionResponse?> GetSessionById(
        int sessionId
    );

    Task<int> GenerateSessions(DateOnly from, DateOnly to, CancellationToken ct);
}