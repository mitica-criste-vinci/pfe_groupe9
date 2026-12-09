import { Component, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { ErrorStateMatcher } from '@angular/material/core';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { GoogleProfileCompletionComponent } from '../../../components/auth/google-profile-completion/google-profile-completion.component';
import { GoogleSignInButtonComponent } from '../../../components/auth/google-sign-in-button/google-sign-in-button.component';
import { GoogleAuthRequest, GoogleAuthResponse, GoogleProfileCompletion, GoogleProfileCompletionRequest } from '../../../models/auth.models';
import { AuthService } from '../../../services/auth.service';
import { getAuthErrorMessage } from '../../../utils/auth-errors';

const matchingPasswords: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const password = control.get('password')?.value;
  const confirmPassword = control.get('confirmPassword')?.value;
  return password === confirmPassword ? null : { passwordMismatch: true };
};

const notFutureDate: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  if (!control.value) return null;
  const selectedDate = new Date(`${control.value}T00:00:00`);
  const today = new Date();
  today.setHours(0, 0, 0, 0);
  return selectedDate > today ? { futureDate: true } : null;
};

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatCardModule, MatFormFieldModule, MatInputModule, MatProgressSpinnerModule, GoogleProfileCompletionComponent, GoogleSignInButtonComponent],
  templateUrl: './register.component.html',
  styleUrl: '../../../styles/auth-pages.css'
})
export class RegisterComponent {
  private readonly formBuilder = inject(FormBuilder).nonNullable;
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly loading = signal(false);
  readonly errorMessage = signal('');
  readonly googleLoading = signal(false);
  readonly googleErrorMessage = signal('');
  readonly googleProfile = signal<GoogleProfileCompletion | null>(null);
  private pendingGoogleToken = '';
  readonly confirmPasswordErrorStateMatcher: ErrorStateMatcher = {
    isErrorState: (control, form) => {
      const passwordMismatch = control?.parent?.hasError('passwordMismatch') ?? false;
      return !!control && (control.invalid || passwordMismatch) && (control.touched || !!form?.submitted);
    }
  };
  readonly form = this.formBuilder.group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.required, Validators.maxLength(100)]],
    birthDate: ['', [Validators.required, notFutureDate]],
    address: ['', [Validators.required, Validators.minLength(5), Validators.maxLength(300)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    password: ['', [Validators.required, Validators.minLength(12), Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$/)]],
    confirmPassword: ['', Validators.required]
  }, { validators: matchingPasswords });

  submit(): void {
    this.errorMessage.set('');
    this.form.markAllAsTouched();
    if (this.form.invalid || this.loading()) return;

    this.loading.set(true);
    this.auth.register(this.form.getRawValue()).subscribe({
      next: () => void this.router.navigateByUrl('/compte'),
      error: (error: unknown) => {
        this.errorMessage.set(getAuthErrorMessage(error, 'La création du compte a échoué. Vérifiez les informations saisies.'));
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
        this.googleErrorMessage.set(getAuthErrorMessage(error, 'La création du compte avec Google a échoué. Réessayez.'));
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
      void this.router.navigateByUrl('/compte');
      return;
    }

    this.googleErrorMessage.set('Google n’a pas retourné les informations nécessaires. Réessayez.');
    this.googleLoading.set(false);
  }
}
