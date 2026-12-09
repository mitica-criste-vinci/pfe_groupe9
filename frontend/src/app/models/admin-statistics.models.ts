export interface AdminStatistics {
  fromDate: string;
  toDate: string;
  summary: AdminStatisticsSummary;
  availableActivities: StatisticsActivityOption[];
  activities: ActivityStatistics[];
  paymentMethods: PaymentMethodStatistics[];
  monthlyRevenue: MonthlyRevenueStatistics[];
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
