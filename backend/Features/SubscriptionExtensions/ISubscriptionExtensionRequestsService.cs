namespace Kineline.Api.Features.SubscriptionExtensions;

public interface ISubscriptionExtensionRequestsService
{
    Task<IReadOnlyList<ClientExtensionRequestDto>> GetMine(string userId, CancellationToken ct);
    Task<CreateExtensionRequestResult> Create(
        int subscriptionId, string userId, CreateExtensionRequest request, CancellationToken ct);
    Task<IReadOnlyList<PendingExtensionRequestDto>> GetPending(CancellationToken ct);
    Task<ExtensionCertificate?> GetCertificate(int requestId, CancellationToken ct);
    Task<ReviewExtensionRequestResult> Approve(int requestId, string managerId, CancellationToken ct);
    Task<ReviewExtensionRequestResult> Reject(
        int requestId, string managerId, string reason, CancellationToken ct);
}
