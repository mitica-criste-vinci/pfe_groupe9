using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface IDeskAccountService
{
    Task<BillingResult<DeskClientCreatedDto>> CreateClient(DeskCreateClientRequest request, CancellationToken ct);
}
