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
  /** Client connecté sans abonnement utilisable : pourquoi (aucun, expiré, plus de séance…). */
  subscriptionIssue: string | null;
}

export type ReservationPaymentMethod = 'Subscription' | 'Cash' | 'Online';

export interface CreateReservationRequest {
  sessionId: number;
  paymentMethod: ReservationPaymentMethod;
  clientSubscriptionId?: number;
  partySize: number;
  /** Personnes invitées par le client connecté, payées en ligne à l’unité. */
  invitedCount?: number;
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
  invitedCount: number;
  /** Page de paiement des invités : la réservation n’est confirmée qu’une fois payée. */
  checkoutUrl: string | null;
  checkoutSessionId: string | null;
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
  invitedCount: number;
  /** Réservation en attente du paiement des invités : lien vers la page de paiement. */
  checkoutUrl: string | null;
  /** Montant payé à l’unité (séance sans abonnement, invités) : non remboursable si le client annule. */
  paidUnitCents: number;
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
