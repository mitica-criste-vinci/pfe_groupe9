import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import { PendingExtensionRequest } from '../models/billing.models';
import {
  ClosurePeriod, CreateClosurePeriodRequest, CreateClosurePeriodResponse
} from '../models/closure-period.models';
import {
  AddParticipantRequest,
  AddParticipantResponse,
  ClientDetail,
  ClientSearchResult,
  ClientSummary,
  ExtendSubscriptionResponse,
  SessionParticipants
} from '../models/admin.models';

@Injectable({ providedIn: 'root' })
export class AdminService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/admin`;

  getSessionParticipants(sessionId: number) {
    return this.http.get<SessionParticipants>(`${this.url}/sessions/${sessionId}/participants`);
  }

  removeParticipant(reservationId: number, restoreCredit: boolean) {
    const params = new HttpParams().set('restoreCredit', restoreCredit);
    return this.http.delete<void>(`${this.url}/reservations/${reservationId}`, { params });
  }

  cancelClientReservation(reservationId: number) {
    return this.http.post<void>(`${this.url}/reservations/${reservationId}/cancel`, {});
  }

  cancelSession(sessionId: number, reason: string) {
    return this.http.post<void>(`${this.url}/sessions/${sessionId}/cancel`, { reason });
  }

  searchClients(search: string, sessionId: number) {
    const params = new HttpParams().set('search', search).set('sessionId', sessionId);
    return this.http.get<ClientSearchResult[]>(`${this.url}/clients`, { params });
  }

  addParticipant(sessionId: number, request: AddParticipantRequest) {
    return this.http.post<AddParticipantResponse>(
      `${this.url}/sessions/${sessionId}/participants`, request);
  }

  lookupClients(search: string) {
    const params = new HttpParams().set('search', search);
    return this.http.get<ClientSummary[]>(`${this.url}/clients/lookup`, { params });
  }

  getClient(userId: string) {
    return this.http.get<ClientDetail>(`${this.url}/clients/${userId}`);
  }

  extendSubscription(subscriptionId: number, days: number, reason?: string, comment?: string | null) {
    return this.http.post<ExtendSubscriptionResponse>(
      `${this.url}/subscriptions/${subscriptionId}/extend`, { days, reason, comment });
  }

  getPendingExtensionRequests() {
    return this.http.get<PendingExtensionRequest[]>(`${this.url}/extension-requests`);
  }

  approveExtensionRequest(requestId: number) {
    return this.http.post<void>(`${this.url}/extension-requests/${requestId}/approve`, {});
  }

  rejectExtensionRequest(requestId: number, reason: string) {
    return this.http.post<void>(`${this.url}/extension-requests/${requestId}/reject`, { reason });
  }

  getExtensionCertificate(requestId: number) {
    return this.http.get(`${this.url}/extension-requests/${requestId}/certificate`, { responseType: 'blob' });
  }

  getClosurePeriods(year: number) {
    return this.http.get<ClosurePeriod[]>(`${this.url}/closure-periods`, {
      params: new HttpParams().set('year', year)
    });
  }

  createClosurePeriod(request: CreateClosurePeriodRequest) {
    return this.http.post<CreateClosurePeriodResponse>(`${this.url}/closure-periods`, request);
  }
}
