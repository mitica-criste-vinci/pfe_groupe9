namespace Kineline.Api.Features.Closures;

public interface IClosuresService
{
    Task<ClosureResponse<IReadOnlyList<ClosurePeriodDto>>> GetClosurePeriods(ClosurePeriodFilters filters,
        CancellationToken ct);

    Task<ClosureResponse<ClosurePeriodDto>> CreateClosurePeriod(NewClosurePeriodDto closurePeriodDto,
        CancellationToken ct);
}