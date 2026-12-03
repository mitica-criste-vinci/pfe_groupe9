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
  }
}
