export interface Participant {
  reservationId: number;
  userId: string | null;
  firstName: string;
  lastName: string;
  email: string;
  paymentMethod: string | null;
  paymentStatus: string | null;
  attendanceStatus: string | null;
  partySize: number;
}

export interface SessionParticipants {
  sessionId: number;
  activityName: string;
  coachName: string | null;
  startsAtUtc: string;
  durationMinutes: number;
  capacity: number;
  status: string;
  participantCount: number;
  participants: Participant[];
}

export interface UsableSubscription {
  id: number;
  planName: string;
  creditsRemaining: number;
  expiresAtUtc: string;
}

export interface ClientSearchResult {
  userId: string;
  firstName: string;
  lastName: string;
  email: string;
  subscriptions: UsableSubscription[];
}

export interface AddParticipantRequest {
  userId: string;
  paymentMethod: 'Subscription' | 'Cash';
  amountCents?: number;
}

export interface AddParticipantResponse {
  reservationId: number;
}
