import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import { AttendanceSession, SaveAttendanceRequest } from '../models/attendance.model';

@Injectable({ providedIn: 'root' })
export class AttendanceService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/attendance/sessions`;

  getParticipants(sessionId: number) {
    return this.http.get<AttendanceSession>(`${this.url}/${sessionId}/participants`);
  }

  save(sessionId: number, request: SaveAttendanceRequest) {
    return this.http.put<void>(`${this.url}/${sessionId}`, request);
  }
}
