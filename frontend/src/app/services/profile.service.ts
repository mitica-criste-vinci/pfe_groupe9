import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_URL } from '../config/api-url';
import { ChangePasswordRequest, MemberProfile, UpdateProfileRequest } from '../models/profile.model';

@Injectable({ providedIn: 'root' })
export class ProfileService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/profile`;

  getProfile(): Observable<MemberProfile> {
    return this.http.get<MemberProfile>(this.url);
  }

  updateProfile(request: UpdateProfileRequest): Observable<MemberProfile> {
    return this.http.put<MemberProfile>(this.url, request);
  }

  changePassword(request: ChangePasswordRequest): Observable<void> {
    return this.http.put<void>(`${this.url}/password`, request);
  }
}
