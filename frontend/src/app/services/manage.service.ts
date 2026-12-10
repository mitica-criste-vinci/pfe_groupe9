import type { Presentation } from '../config/activities';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import {
  ActivityAdmin, Adjustment, AdjustmentReason, BoardFilter, CreateActivityRequest, PlanAdmin, PlanRemoval, PlanRequest,
  ScheduleChange, ScheduleRequest, SubscriptionBoard, SubscriptionRow
} from '../models/manage.models';

@Injectable({ providedIn: 'root' })
export class ManageService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/manage`;

  getCatalog() { return this.http.get<ActivityAdmin[]>(`${this.url}/catalog`); }
  createActivity(request: CreateActivityRequest) { return this.http.post<ActivityAdmin>(`${this.url}/activities`, request); }
  updateActivity(id: number, name: string, isActive: boolean, startsOn: string | null, summary = '', description = '') {
    return this.http.put<ActivityAdmin>(`${this.url}/activities/${id}`, { name, isActive, startsOn, summary, description });
  }
  /** Page de présentation : brouillon (aperçu gestionnaire), puis publication pour les clients. */
  savePresentationDraft(id: number, presentation: Presentation) {
    return this.http.put<ActivityAdmin>(`${this.url}/activities/${id}/presentation/draft`, presentation);
  }
  publishPresentation(id: number) { return this.http.post<ActivityAdmin>(`${this.url}/activities/${id}/presentation/publish`, {}); }
  discardPresentationDraft(id: number) { return this.http.delete<ActivityAdmin>(`${this.url}/activities/${id}/presentation/draft`); }
  createSchedule(request: ScheduleRequest) { return this.http.post<ScheduleChange>(`${this.url}/schedules`, request); }
  updateSchedule(id: number, request: ScheduleRequest) { return this.http.put<ScheduleChange>(`${this.url}/schedules/${id}`, request); }
  deleteSchedule(id: number) { return this.http.delete<ScheduleChange>(`${this.url}/schedules/${id}`); }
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
