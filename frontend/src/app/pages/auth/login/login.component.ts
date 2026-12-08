import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { GoogleProfileCompletionComponent } from '../../../components/auth/google-profile-completion/google-profile-completion.component';
import { GoogleSignInButtonComponent } from '../../../components/auth/google-sign-in-button/google-sign-in-button.component';
import { GoogleAuthRequest, GoogleAuthResponse, GoogleProfileCompletion, GoogleProfileCompletionRequest } from '../../../models/auth.models';
import { AuthService } from '../../../services/auth.service';
import { getAuthErrorMessage } from '../../../utils/auth-errors';

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatCardModule, MatFormFieldModule, MatInputModule, MatProgressSpinnerModule, GoogleProfileCompletionComponent, GoogleSignInButtonComponent],
  templateUrl: './login.component.html',
  styleUrl: '../../../styles/auth-pages.css'
})
export class LoginComponent {
  private readonly formBuilder = inject(FormBuilder).nonNullable;
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  readonly loading = signal(false);
  readonly errorMessage = signal('');
  readonly googleLoading = signal(false);
  readonly googleErrorMessage = signal('');
  readonly googleProfile = signal<GoogleProfileCompletion | null>(null);
  private pendingGoogleToken = '';
  readonly form = this.formBuilder.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: ['', Validators.required]
  });

  submit(): void {
    this.errorMessage.set('');
    this.form.markAllAsTouched();
    if (this.form.invalid || this.loading()) return;

    this.loading.set(true);
    this.auth.login(this.form.getRawValue()).subscribe({
      next: () => {
        const redirectTo = this.route.snapshot.queryParamMap.get('redirectTo');
        const safeRedirect = redirectTo?.startsWith('/') && !redirectTo.startsWith('//') &&
          !['/connexion', '/inscription'].includes(redirectTo) ? redirectTo : '/compte';
        void this.router.navigateByUrl(safeRedirect);
      },
      error: (error: unknown) => {
        this.errorMessage.set(getAuthErrorMessage(error, 'La connexion a échoué. Réessayez.'));
        this.loading.set(false);
      },
      complete: () => this.loading.set(false)
    });
  }

  onGoogleCredential(idToken: string): void {
    if (this.googleLoading()) return;
    this.pendingGoogleToken = idToken;
    this.googleErrorMessage.set('');
    this.googleLoading.set(true);
    this.authenticateWithGoogle({ idToken });
  }

  completeGoogleProfile(profile: GoogleProfileCompletionRequest): void {
    if (!this.pendingGoogleToken || this.googleLoading()) return;
    this.googleErrorMessage.set('');
    this.googleLoading.set(true);
    this.authenticateWithGoogle({ idToken: this.pendingGoogleToken, ...profile });
  }

  cancelGoogleProfile(): void {
    this.pendingGoogleToken = '';
    this.googleProfile.set(null);
    this.googleErrorMessage.set('');
  }

  private authenticateWithGoogle(request: GoogleAuthRequest): void {
    this.auth.authenticateWithGoogle(request).subscribe({
      next: (response) => this.handleGoogleResponse(response),
      error: (error: unknown) => {
        this.googleErrorMessage.set(getAuthErrorMessage(error, 'La connexion avec Google a échoué. Réessayez.'));
        this.googleLoading.set(false);
      }
    });
  }

  private handleGoogleResponse(response: GoogleAuthResponse): void {
    if (response.requiresProfileCompletion && response.profile) {
      this.googleProfile.set(response.profile);
      this.googleLoading.set(false);
      return;
    }

    if (response.authentication) {
      this.pendingGoogleToken = '';
      this.navigateAfterLogin();
      return;
    }

    this.googleErrorMessage.set('Google n’a pas retourné les informations nécessaires. Réessayez.');
    this.googleLoading.set(false);
  }

  private navigateAfterLogin(): void {
    const redirectTo = this.route.snapshot.queryParamMap.get('redirectTo');
    const safeRedirect = redirectTo?.startsWith('/') && !redirectTo.startsWith('//') &&
      !['/connexion', '/inscription'].includes(redirectTo) ? redirectTo : '/compte';
    void this.router.navigateByUrl(safeRedirect);
  }
}
