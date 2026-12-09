namespace Kineline.Api.Features.ClosurePeriods;

public interface IClosurePeriodsService
{
    Task<ClosureResponse<IReadOnlyList<ClosurePeriodDto>>> GetClosurePeriods(
        ClosurePeriodFilters filters, CancellationToken ct);

    Task<ClosureResponse<ClosurePeriodDto>> CreateClosurePeriod(
        NewClosurePeriodDto closurePeriod, CancellationToken ct);

    Task<IReadOnlyList<ClosurePeriodResponse>> ListPublicAsync(int year, CancellationToken ct);

    Task<IReadOnlyList<ClosurePeriodResponse>> ListAdminAsync(int year, CancellationToken ct);

    Task<ClosureResponse<AdminClosurePeriodCreationResult>> CreateAdminAsync(
        CreateClosurePeriodRequest request, string managerId, CancellationToken ct);

    Task<ClosurePeriodResponse?> GetByIdAsync(int id, CancellationToken ct);
}
