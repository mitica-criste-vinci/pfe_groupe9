using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface IAdminClientsService
{
    Task<IReadOnlyList<ClientSummaryResponse>> SearchClients(string search, CancellationToken ct);

    Task<ClientDetailResponse?> GetClient(string userId, CancellationToken ct);

    Task<ExtendSubscriptionResponse?> ExtendSubscription(int subscriptionId, ExtendSubscriptionRequest request, string managerId, CancellationToken ct);
}