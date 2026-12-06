import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import { ActivityFullDto } from '../models/activity.model';

@Injectable({ providedIn: 'root' })
export class ActivitiesService {
  private readonly http = inject(HttpClient);

  getById(activityId: number) {
    return this.http.get<ActivityFullDto>(`${API_URL}/activities/${activityId}`);
  }
}
