<<<<<<< HEAD
import { HttpClient, HttpParams } from "@angular/common/http";
import { Injectable, inject } from "@angular/core";
import { API_URL } from "../config/api-url";
import {
  Activity,
  ActivitySettings,
  Session,
  SessionFilters,
} from "../models/session.model";

@Injectable({ providedIn: "root" })
export class SessionsService {
  private readonly http = inject(HttpClient);

  list({ date, activity }: SessionFilters) {
    let params = new HttpParams().set("activity", activity);
    if (date) params = params.set("date", date);
    return this.http.get<Session[]>(`${API_URL}/sessions`, { params });
  }

  listActivities() {
    return this.http.get<Activity[]>(`${API_URL}/activities`);
  }

  updateActivity(code: string, settings: ActivitySettings) {
    return this.http.patch<Activity>(
      `${API_URL}/activities/${encodeURIComponent(code)}`,
      settings,
    );
=======
import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import { Session } from '../models/session.model';

export interface SessionDateFilters {
  startDateInclusive?: string;
  endDateExclusive?: string;
}

@Injectable({ providedIn: 'root' })
export class SessionsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/sessions`;

  list(filters: SessionDateFilters, activityId?: number) {
    let params = new HttpParams();
    if (filters.startDateInclusive) params = params.set('startDateInclusive', filters.startDateInclusive);
    if (filters.endDateExclusive) params = params.set('endDateExclusive', filters.endDateExclusive);

    const url = activityId === undefined ? this.url : `${this.url}/${activityId}`;
    return this.http.get<Session[]>(url, { params });
  }

  getById(sessionId: number) {
    return this.http.get<Session>(`${this.url}/details/${sessionId}`);
>>>>>>> origin/dev
  }
}
