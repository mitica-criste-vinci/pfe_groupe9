import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import {
  ActivityAdmin, Adjustment, AdjustmentReason, BoardFilter, PlanAdmin, PlanRemoval, PlanRequest,
  SubscriptionBoard, SubscriptionRow
} from '../models/manage.models';

@Injectable({ providedIn: 'root' })
export class ManageService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/manage`;

  getCatalog() { return this.http.get<ActivityAdmin[]>(`${this.url}/catalog`); }
  createActivity(name: string) { return this.http.post<ActivityAdmin>(`${this.url}/activities`, { name, isActive: true }); }
  updateActivity(id: number, name: string, isActive: boolean) {
    return this.http.put<ActivityAdmin>(`${this.url}/activities/${id}`, { name, isActive });
  }
  createPlan(request: PlanRequest) { return this.http.post<PlanAdmin>(`${this.url}/plans`, request); }
  updatePlan(id: number, request: PlanRequest) { return this.http.put<PlanAdmin>(`${this.url}/plans/${id}`, request); }
  removePlan(id: number) { return this.http.delete<PlanRemoval>(`${this.url}/plans/${id}`); }

  getBoard(filter: BoardFilter, activityId: number | null, search: string) {
    let params = new HttpParams().set('filter', filter);
    if (activityId) params = params.set('activityId', activityId);
    if (search.trim()) params = params.set('search', search.trim());
    return this.http.get<SubscriptionBoard>(`${this.url}/subscriptions`, { params });
  }

  adjustCredits(subscriptionId: number, delta: number, reason: AdjustmentReason, comment: string | null) {
    return this.http.post<SubscriptionRow>(`${this.url}/subscriptions/${subscriptionId}/credits`, { delta, reason, comment });
  }

  getJournal(options: { subscriptionId?: number; userId?: string; take?: number } = {}) {
    let params = new HttpParams().set('take', options.take ?? 100);
    if (options.subscriptionId) params = params.set('subscriptionId', options.subscriptionId);
    if (options.userId) params = params.set('userId', options.userId);
    return this.http.get<Adjustment[]>(`${this.url}/journal`, { params });
  }
}
