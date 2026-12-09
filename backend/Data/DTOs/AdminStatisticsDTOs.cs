namespace Kineline.Api.Data.DTOs;

public sealed record AdminStatisticsResponse(
    DateOnly FromDate,
    DateOnly ToDate,
    AdminStatisticsSummary Summary,
    IReadOnlyList<StatisticsActivityOption> AvailableActivities,
    IReadOnlyList<ActivityStatisticsResponse> Activities,
    IReadOnlyList<PaymentMethodStatisticsResponse> PaymentMethods,
    IReadOnlyList<MonthlyRevenueStatisticsResponse> MonthlyRevenue);

public sealed record StatisticsActivityOption(int Id, string Name);

public sealed record AdminStatisticsSummary(
    int TotalClients,
    int ActiveClients,
    int EngagedClients,
    int SessionCount,
    int CompletedSessionCount,
    int CancelledSessionCount,
    int ReservationCount,
    long ReservedPlaces,
    int CancelledReservationCount,
    double OccupancyRate,
    long PresentPlaces,
    long AbsentPlaces,
    long UnmarkedPlaces,
    int PaidPaymentCount,
    long CollectedAmountCents,
    int ActiveSubscriptionCount,
    int ExpiredSubscriptionCount,
    int ExpiringSubscriptionCount,
    long ActiveCreditsRemaining,
    int PendingExtensionRequestCount,
    int ApprovedExtensionRequestCount,
    int RejectedExtensionRequestCount);

public sealed record ActivityStatisticsResponse(
    int ActivityId,
    string ActivityName,
    int SessionCount,
    int CancelledSessionCount,
    int ReservationCount,
    long ReservedPlaces,
    long Capacity,
    double OccupancyRate);

public sealed record PaymentMethodStatisticsResponse(
    string Method,
    int PaymentCount,
    long AmountCents);

public sealed record MonthlyRevenueStatisticsResponse(
    int Year,
    int Month,
    int PaymentCount,
    long AmountCents);
