import { SessionStatus } from '../models/session.model';
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';

export interface ReservationSubscriptionOption {
  id: number;
  planName: string;
  creditsRemaining: number;
  expiresAtUtc: string;
}

export interface ReservationOptions {
  sessionId: number;
  activityName: string;
  startsAtUtc: string;
  durationMinutes: number;
  capacity: number;
  reservedCount: number;
  status: SessionStatus;
  cancellationReason: string | null;
  oneShotPriceCents: number;
  validSubscriptions: ReservationSubscriptionOption[];
}

export type ReservationPaymentMethod = 'Subscription' | 'Cash';

export interface CreateReservationRequest {
  sessionId: number;
  paymentMethod: ReservationPaymentMethod;
  clientSubscriptionId?: number;
  partySize: number;
  guestFirstName?: string;
  guestLastName?: string;
  guestEmail?: string;
}

export interface CreateReservationResponse {
  reservationId: number;
  sessionId: number;
  paymentMethod: ReservationPaymentMethod;
  paymentStatus: string;
  amountCents: number;
  creditsRemaining: number | null;
  partySize: number;
}

export interface MyReservation {
  reservationId: number;
  sessionId: number;
  activityName: string;
  startsAtUtc: string;
  durationMinutes: number;
  partySize: number;
  usesSubscription: boolean;
  status: string;
  cancelledAtUtc: string | null;
  attendanceStatus: string | null;
  cancellationDeadlineUtc: string;
  canCancel: boolean;
  /** Date limite dépassée : annuler libère la place mais la séance reste décomptée. */
  cancellationIsLate: boolean;
}

export interface CancelReservationResponse {
  creditLost: boolean;
  message: string;
}

@Injectable({ providedIn: 'root' })
export class ReservationsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/reservations`;

  getOptions(sessionId: number) {
    return this.http.get<ReservationOptions>(`${this.url}/sessions/${sessionId}/options`);
  }

  getMine() {
    return this.http.get<MyReservation[]>(`${this.url}/mine`);
  }

  cancel(reservationId: number) {
    return this.http.delete<CancelReservationResponse>(`${this.url}/${reservationId}`);
  }

  create(request: CreateReservationRequest) {
    return this.http.post<CreateReservationResponse>(this.url, request);
  }
}
