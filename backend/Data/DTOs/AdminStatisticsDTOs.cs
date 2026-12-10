namespace Kineline.Api.Data.DTOs;

public sealed record AdminStatisticsResponse(
    DateOnly FromDate,
    DateOnly ToDate,
    AdminStatisticsSummary Summary,
    IReadOnlyList<StatisticsActivityOption> AvailableActivities,
    IReadOnlyList<ActivityStatisticsResponse> Activities,
    IReadOnlyList<PaymentMethodStatisticsResponse> PaymentMethods,
    IReadOnlyList<MonthlyRevenueStatisticsResponse> MonthlyRevenue,
    string TrendGranularity,
    IReadOnlyList<AttendanceTrendPoint> AttendanceTrend,
    IReadOnlyList<WeekdayStatisticsResponse> Weekdays,
    IReadOnlyList<TopClientStatisticsResponse> TopClients);

/// <summary>Fréquentation d'une semaine (ou d'un mois sur une longue période).</summary>
public sealed record AttendanceTrendPoint(
    DateOnly PeriodStart,
    int SessionCount,
    long Capacity,
    long ReservedPlaces,
    long PresentPlaces,
    long AbsentPlaces);

/// <summary>Affluence moyenne par jour de la semaine (0 = dimanche … 6 = samedi).</summary>
public sealed record WeekdayStatisticsResponse(
    int DayOfWeek,
    int SessionCount,
    long ReservedPlaces,
    long Capacity,
    double OccupancyRate);

public sealed record TopClientStatisticsResponse(
    string UserId,
    string FirstName,
    string LastName,
    int PresentCount,
    int AbsentCount,
    double AttendanceRate);

/// <summary>Suivi d'un client : assiduité, habitudes et historique de ses abonnements.</summary>
public sealed record ClientStatisticsResponse(
    string UserId,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    DateTimeOffset? FirstSeenUtc,
    DateTimeOffset? LastAttendedUtc,
    int ReservationCount,
    int CancelledCount,
    int UpcomingCount,
    int PresentCount,
    int AbsentCount,
    int UnmarkedCount,
    double AttendanceRate,
    double AbsenceRate,
    double CancellationRate,
    double AverageSessionsPerMonth,
    int? FavoriteDayOfWeek,
    string? FavoriteTime,
    long TotalSpentCents,
    int SubscriptionCount,
    double? AverageDaysBetweenPurchases,
    long CreditsLost,
    IReadOnlyList<ClientMonthStatistics> Months,
    IReadOnlyList<ClientActivityStatistics> Activities,
    IReadOnlyList<ClientWeekdayStatistics> Weekdays,
    IReadOnlyList<ClientSubscriptionStatistics> Subscriptions);

public sealed record ClientMonthStatistics(int Year, int Month, int Present, int Absent, int Cancelled, int Unmarked);

public sealed record ClientActivityStatistics(string ActivityName, int Present, int Absent);

public sealed record ClientWeekdayStatistics(int DayOfWeek, int Count);

public sealed record ClientSubscriptionStatistics(
    int Id,
    string PlanName,
    string ActivityName,
    DateTimeOffset PurchasedAtUtc,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset ExpiresAtUtc,
    int CreditsTotal,
    int CreditsRemaining,
    string State);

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
