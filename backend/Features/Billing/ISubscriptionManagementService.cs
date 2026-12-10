using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface ISubscriptionManagementService
{
    Task<IReadOnlyList<ActivityAdminDto>> GetCatalog(CancellationToken ct);
    Task<BillingResult<ActivityAdminDto>> CreateActivity(CreateActivityRequest request, CancellationToken ct);
    Task<BillingResult<ActivityAdminDto>> UpdateActivity(int id, ActivityRequest request, CancellationToken ct);
    Task<BillingResult<ActivityAdminDto>> SavePresentationDraft(int id, PresentationDto presentation, CancellationToken ct);
    Task<BillingResult<ActivityAdminDto>> PublishPresentationDraft(int id, CancellationToken ct);
    Task<BillingResult<ActivityAdminDto>> DiscardPresentationDraft(int id, CancellationToken ct);
    Task<BillingResult<PlanAdminDto>> CreatePlan(PlanRequest request, CancellationToken ct);
    Task<BillingResult<PlanAdminDto>> UpdatePlan(int id, PlanRequest request, CancellationToken ct);
    Task<BillingResult<PlanRemovalDto>> RemovePlan(int id, CancellationToken ct);

    Task<SubscriptionBoardDto> GetBoard(string? filter, int? activityId, string? search, CancellationToken ct);
    Task<BillingResult<SubscriptionRowDto>> AdjustCredits(int subscriptionId, AdjustCreditsRequest request, string staffUserId, CancellationToken ct);
    Task<IReadOnlyList<AdjustmentDto>> GetJournal(int? subscriptionId, string? userId, int take, CancellationToken ct);
}
