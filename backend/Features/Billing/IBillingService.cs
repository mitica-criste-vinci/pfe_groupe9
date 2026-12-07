using Kineline.Api.Data.DTOs;

namespace Kineline.Api.Services;

public interface IBillingService
{
    Task<IReadOnlyList<PlanDto>> GetPlans(int? activityId, CancellationToken ct);
    Task<ClientBillingOverview?> GetClientOverview(string userId, CancellationToken ct);
    Task<IReadOnlyList<DeskClientDto>> SearchClients(string search, CancellationToken ct);

    Task<BillingResult<CheckoutStartedDto>> StartCheckout(
        string userId, int planId, string method, string? recordedByUserId, CancellationToken ct);
    Task<CheckoutInfoDto?> GetCheckout(string sessionId, CancellationToken ct);
    Task<BillingResult<PaymentStatusDto>> CompleteCheckout(
        string sessionId, bool succeeded, string? instrument, CancellationToken ct);
    Task<BillingResult<PaymentStatusDto>> GetPaymentStatus(
        int paymentId, string requesterId, bool requesterIsStaff, CancellationToken ct);
    Task<BillingResult<PaymentStatusDto>> CancelPending(int paymentId, CancellationToken ct);

    Task<BillingResult<DeskSaleResponse>> SellAtDesk(
        string staffUserId, DeskSaleRequest request, CancellationToken ct);
    Task<DailySummaryDto> GetDailySummary(DateOnly date, CancellationToken ct);
}
