import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import {
  CheckoutInfo, CheckoutStarted, ClientBillingOverview, ClientExtensionRequest, DailySummary, DeskClient,
  DeskClientCreated, DeskCreateClientRequest, DeskSaleRequest, DeskSaleResponse, PaymentStatusResult, Plan
} from '../models/billing.models';

@Injectable({ providedIn: 'root' })
export class BillingService {
  private readonly http = inject(HttpClient);

  getPlans(activityId?: number) {
    const params = activityId ? new HttpParams().set('activityId', activityId) : undefined;
    return this.http.get<Plan[]>(`${API_URL}/plans`, { params });
  }

  // Client
  getMine() { return this.http.get<ClientBillingOverview>(`${API_URL}/billing/me`); }
  startCheckout(planId: number) { return this.http.post<CheckoutStarted>(`${API_URL}/billing/checkout`, { planId }); }
  getPaymentStatus(paymentId: number) { return this.http.get<PaymentStatusResult>(`${API_URL}/billing/payments/${paymentId}`); }
  getExtensionRequests() {
    return this.http.get<ClientExtensionRequest[]>(`${API_URL}/billing/extension-requests/mine`);
  }
  requestExtension(subscriptionId: number, form: FormData) {
    return this.http.post<void>(`${API_URL}/billing/extension-requests/${subscriptionId}`, form);
  }

  // Page de paiement (publique)
  getCheckout(sessionId: string) { return this.http.get<CheckoutInfo>(`${API_URL}/checkout/${sessionId}`); }
  completeCheckout(sessionId: string, succeeded: boolean, instrument: string) {
    return this.http.post<PaymentStatusResult>(`${API_URL}/checkout/${sessionId}/complete`, { succeeded, instrument });
  }

  // Accueil
  searchClients(search: string) {
    return this.http.get<DeskClient[]>(`${API_URL}/desk/clients`, { params: new HttpParams().set('search', search) });
  }
  createClient(request: DeskCreateClientRequest) { return this.http.post<DeskClientCreated>(`${API_URL}/desk/clients`, request); }
  getClient(userId: string) { return this.http.get<ClientBillingOverview>(`${API_URL}/desk/clients/${userId}`); }
  sell(request: DeskSaleRequest) { return this.http.post<DeskSaleResponse>(`${API_URL}/desk/sales`, request); }
  startQr(userId: string, planId: number) {
    return this.http.post<CheckoutStarted>(`${API_URL}/desk/qr-checkouts`, { userId, planId });
  }
  cancelPending(paymentId: number) {
    return this.http.post<PaymentStatusResult>(`${API_URL}/desk/payments/${paymentId}/cancel`, {});
  }
  getSummary(date?: string) {
    const params = date ? new HttpParams().set('date', date) : undefined;
    return this.http.get<DailySummary>(`${API_URL}/desk/summary`, { params });
  }
}
