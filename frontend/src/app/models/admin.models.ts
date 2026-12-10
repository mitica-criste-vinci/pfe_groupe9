import { SessionStatus } from './session.model';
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
  status: SessionStatus;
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

export interface ClientSummary {
  userId: string;
  firstName: string;
  lastName: string;
  email: string;
}

export interface ClientSubscription {
  id: number;
  planName: string;
  activityName: string | null;
  purchasedAtUtc: string;
  startsAtUtc: string;
  expiresAtUtc: string;
  creditsRemaining: number;
  creditsGranted: number;
}

export interface ClientReservation {
  reservationId: number;
  sessionId: number;
  activityName: string;
  startsAtUtc: string;
}

export interface ClientDetail {
  userId: string;
  firstName: string;
  lastName: string;
  email: string;
  phoneNumber: string | null;
  subscriptions: ClientSubscription[];
  upcomingReservations: ClientReservation[];
}

export interface ExtendSubscriptionResponse {
  subscriptionId: number;
  expiresAtUtc: string;
}
