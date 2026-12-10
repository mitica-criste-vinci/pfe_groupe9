export interface AdminStatistics {
  fromDate: string;
  toDate: string;
  summary: AdminStatisticsSummary;
  availableActivities: StatisticsActivityOption[];
  activities: ActivityStatistics[];
  paymentMethods: PaymentMethodStatistics[];
  monthlyRevenue: MonthlyRevenueStatistics[];
  trendGranularity: 'week' | 'month';
  attendanceTrend: AttendanceTrendPoint[];
  weekdays: WeekdayStatistics[];
  topClients: TopClientStatistics[];
}

export interface AttendanceTrendPoint {
  periodStart: string;
  sessionCount: number;
  capacity: number;
  reservedPlaces: number;
  presentPlaces: number;
  absentPlaces: number;
}

/** 0 = dimanche … 6 = samedi. */
export interface WeekdayStatistics {
  dayOfWeek: number;
  sessionCount: number;
  reservedPlaces: number;
  capacity: number;
  occupancyRate: number;
}

export interface TopClientStatistics {
  userId: string;
  firstName: string;
  lastName: string;
  presentCount: number;
  absentCount: number;
  attendanceRate: number;
}

export interface ClientStatistics {
  userId: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber: string | null;
  firstSeenUtc: string | null;
  lastAttendedUtc: string | null;
  reservationCount: number;
  cancelledCount: number;
  upcomingCount: number;
  presentCount: number;
  absentCount: number;
  unmarkedCount: number;
  attendanceRate: number;
  absenceRate: number;
  cancellationRate: number;
  averageSessionsPerMonth: number;
  favoriteDayOfWeek: number | null;
  favoriteTime: string | null;
  totalSpentCents: number;
  subscriptionCount: number;
  averageDaysBetweenPurchases: number | null;
  creditsLost: number;
  months: { year: number; month: number; present: number; absent: number; cancelled: number; unmarked: number }[];
  activities: { activityName: string; present: number; absent: number }[];
  weekdays: { dayOfWeek: number; count: number }[];
  subscriptions: ClientSubscriptionStatistics[];
}

export interface ClientSubscriptionStatistics {
  id: number;
  planName: string;
  activityName: string;
  purchasedAtUtc: string;
  startsAtUtc: string;
  expiresAtUtc: string;
  creditsTotal: number;
  creditsRemaining: number;
  state: 'Active' | 'Upcoming' | 'Exhausted' | 'Expired';
}

export interface StatisticsActivityOption {
  id: number;
  name: string;
}

export interface AdminStatisticsSummary {
  totalClients: number;
  activeClients: number;
  engagedClients: number;
  sessionCount: number;
  completedSessionCount: number;
  cancelledSessionCount: number;
  reservationCount: number;
  reservedPlaces: number;
  cancelledReservationCount: number;
  occupancyRate: number;
  presentPlaces: number;
  absentPlaces: number;
  unmarkedPlaces: number;
  paidPaymentCount: number;
  collectedAmountCents: number;
  activeSubscriptionCount: number;
  expiredSubscriptionCount: number;
  expiringSubscriptionCount: number;
  activeCreditsRemaining: number;
  pendingExtensionRequestCount: number;
  approvedExtensionRequestCount: number;
  rejectedExtensionRequestCount: number;
}

export interface ActivityStatistics {
  activityId: number;
  activityName: string;
  sessionCount: number;
  cancelledSessionCount: number;
  reservationCount: number;
  reservedPlaces: number;
  capacity: number;
  occupancyRate: number;
}

export interface PaymentMethodStatistics {
  method: string;
  paymentCount: number;
  amountCents: number;
}

export interface MonthlyRevenueStatistics {
  year: number;
  month: number;
  paymentCount: number;
  amountCents: number;
}
