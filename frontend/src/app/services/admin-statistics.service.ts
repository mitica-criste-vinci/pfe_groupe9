import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import { AdminStatistics, ClientStatistics } from '../models/admin-statistics.models';

@Injectable({ providedIn: 'root' })
export class AdminStatisticsService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/admin/statistics`;

  getStatistics(fromDate: string, toDate: string, activityId: number | null) {
    const params = new HttpParams()
      .set('fromDate', fromDate)
      .set('toDate', toDate);
    const filteredParams = activityId === null
      ? params
      : params.set('activityId', activityId);
    return this.http.get<AdminStatistics>(this.url, { params: filteredParams });
  }

  getClientStatistics(userId: string) {
    return this.http.get<ClientStatistics>(`${this.url}/clients/${encodeURIComponent(userId)}`);
  }
}
