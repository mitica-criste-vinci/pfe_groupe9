import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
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

/** Nouveautés de l’accueil fermées pendant cette connexion. */
const DISMISSED_NEWS_KEY = 'kineline.dismissedNews';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly tokenState = signal<string | null>(null);
  readonly user = signal<AuthUser | null>(null);
  /** Nouveautés de l’accueil fermées par la croix : elles réapparaissent à la prochaine connexion. */
  readonly dismissedNews = signal<ReadonlySet<string>>(new Set(this.readStoredList(DISMISSED_NEWS_KEY)));
  readonly isManager = computed(() => this.user()?.roles.includes('Gestionnaire') ?? false);
  /** Étudiants et gestionnaires : ils travaillent pour le centre et n’utilisent pas les fonctions client. */
  readonly isStaff = computed(() => this.user()?.roles.some(role => role === 'Etudiant' || role === 'Gestionnaire') ?? false);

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
    this.resetDismissedNews();
    try {
      sessionStorage.removeItem('kineline.accessToken');
    } catch {
      // Storage may be unavailable in the browser; the in-memory session is still cleared.
    }
  }

  private accept(response: AuthResponse): void {
    this.tokenState.set(response.accessToken);
    this.user.set(response.user);
    this.resetDismissedNews();
    try {
      sessionStorage.setItem('kineline.accessToken', response.accessToken);
    } catch {
      // Keep the session usable until refresh even when browser storage is unavailable.
    }
  }

  /** Masque une nouveauté de l’accueil jusqu’à la prochaine connexion (ou déconnexion). */
  dismissNews(key: string): void {
    this.dismissedNews.update(keys => new Set(keys).add(key));
    try {
      sessionStorage.setItem(DISMISSED_NEWS_KEY, JSON.stringify([...this.dismissedNews()]));
    } catch {
      // Sans stockage, la nouveauté reste masquée jusqu’au rechargement de la page.
    }
  }

  private resetDismissedNews(): void {
    this.dismissedNews.set(new Set());
    try {
      sessionStorage.removeItem(DISMISSED_NEWS_KEY);
    } catch {
      // Storage may be unavailable; the in-memory list is already cleared.
    }
  }

  private readStoredList(key: string): string[] {
    try {
      const parsed: unknown = JSON.parse(sessionStorage.getItem(key) ?? '[]');
      return Array.isArray(parsed) ? parsed.filter((item): item is string => typeof item === 'string') : [];
    } catch {
      return [];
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
