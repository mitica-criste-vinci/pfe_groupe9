import { HttpClient, HttpParams } from "@angular/common/http";
import { Injectable, inject } from "@angular/core";
import { API_URL } from "../config/api-url";
import { Session } from "../models/session.model";

export interface SessionDateFilters {
  startDateInclusive?: string;
  endDateExclusive?: string;
}

@Injectable({ providedIn: "root" })
export class SessionsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/sessions`;

  list(filters: SessionDateFilters, activityId?: number) {
    let params = new HttpParams();
    if (filters.startDateInclusive)
      params = params.set("startDateInclusive", filters.startDateInclusive);
    if (filters.endDateExclusive)
      params = params.set("endDateExclusive", filters.endDateExclusive);

    const url =
      activityId === undefined
        ? this.url
        : `${API_URL}/activities/${activityId}/sessions`;
    return this.http.get<Session[]>(url, { params });
  }

  getById(sessionId: number) {
    return this.http.get<Session>(`${this.url}/${sessionId}`);
  }
}
