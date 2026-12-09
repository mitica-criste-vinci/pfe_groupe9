export interface ClosurePeriod {
  id: number;
  startsAtUtc: string;
  endsAtUtc: string;
  reason: string;
  isPublicHoliday: boolean;
}

export interface CreateClosurePeriodRequest {
  startsOn: string;
  endsOn: string;
  reason: string;
}

export interface CreateClosurePeriodResponse {
  period: ClosurePeriod;
  cancelledSessionCount: number;
}
