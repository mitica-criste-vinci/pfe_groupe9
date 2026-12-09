import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { API_URL } from '../config/api-url';
import {
  AuthResponse,
  AuthUser,
  GoogleAuthRequest,
  GoogleAuthResponse,
  GoogleClientConfig,
  LoginRequest,
  RegisterRequest
} from '../models/auth.models';
import { MemberProfile } from '../models/profile.model';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly tokenState = signal<string | null>(null);
  readonly user = signal<AuthUser | null>(null);

  constructor() {
    const token = this.readStoredToken();
    if (!token) return;

    this.tokenState.set(token);
    // Différé : l’intercepteur HTTP injecte AuthService, qui n’existe pas encore pendant ce constructeur
    // (dépendance circulaire qui faisait échouer silencieusement le chargement du profil après un rafraîchissement).
    queueMicrotask(() => this.getProfile().subscribe({
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 401) this.logout();
      }
    }));
  }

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

  getGoogleClientConfig(): Observable<GoogleClientConfig> {
    return this.http.get<GoogleClientConfig>(`${API_URL}/auth/google/config`);
  }

  authenticateWithGoogle(request: GoogleAuthRequest): Observable<GoogleAuthResponse> {
    return this.http.post<GoogleAuthResponse>(`${API_URL}/auth/google`, request).pipe(
      tap((response) => {
        if (response.authentication) this.accept(response.authentication);
      })
    );
  }

  getProfile(): Observable<AuthUser> {
    return this.http.get<AuthUser>(`${API_URL}/auth/me`).pipe(
      tap((profile) => this.user.set(profile))
    );
  }

  updateCurrentUser(profile: Pick<MemberProfile, 'firstName' | 'lastName' | 'email'>): void {
    this.user.update((current) => current ? { ...current, ...profile } : current);
  }

  logout(): void {
    this.tokenState.set(null);
    this.user.set(null);
    try {
      sessionStorage.removeItem('kineline.accessToken');
    } catch {
      // Storage may be unavailable in the browser; the in-memory session is still cleared.
    }
  }

  private accept(response: AuthResponse): void {
    this.tokenState.set(response.accessToken);
    this.user.set(response.user);
    try {
      sessionStorage.setItem('kineline.accessToken', response.accessToken);
    } catch {
      // Keep the session usable until refresh even when browser storage is unavailable.
    }
  }

  private readStoredToken(): string | null {
    try {
      return sessionStorage.getItem('kineline.accessToken');
    } catch {
      return null;
    }
  }
}
