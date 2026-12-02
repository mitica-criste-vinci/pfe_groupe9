import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { API_URL } from '../config/api-url';
import { AuthResponse, AuthUser, LoginRequest, RegisterRequest } from '../models/auth.models';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly tokenState = signal<string | null>(null);
  readonly user = signal<AuthUser | null>(null);

  get accessToken(): string | null {
    return this.tokenState();
  }

  register(request: RegisterRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${API_URL}/auth/register`, request).pipe(
      tap((response) => this.accept(response))
    );
  }

  login(request: LoginRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${API_URL}/auth/login`, request).pipe(
      tap((response) => this.accept(response))
    );
  }

  getProfile(): Observable<AuthUser> {
    return this.http.get<AuthUser>(`${API_URL}/auth/me`).pipe(
      tap((profile) => this.user.set(profile))
    );
  }

  logout(): void {
    this.tokenState.set(null);
    this.user.set(null);
  }

  private accept(response: AuthResponse): void {
    this.tokenState.set(response.accessToken);
    this.user.set(response.user);
  }
}
