import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { ErrorStateMatcher } from '@angular/material/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDividerModule } from '@angular/material/divider';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MemberProfile } from '../../../models/profile.model';
import { AuthService } from '../../../services/auth.service';
import { ProfileService } from '../../../services/profile.service';
import { getAuthErrorMessage } from '../../../utils/auth-errors';

const smsPhoneRequired: ValidatorFn = (control) => {
  const phoneNumber = control.get('phoneNumber')?.value as string | undefined;
  const acceptsSms = control.get('smsContactConsent')?.value as boolean | undefined;
  return acceptsSms && !phoneNumber?.trim() ? { smsPhoneRequired: true } : null;
};

const belgianPhoneNumber: ValidatorFn = (control) => {
  const phoneNumber = control.value as string;
  if (!phoneNumber) return null;

  const digits = phoneNumber.replace(/\D/g, '');
  return /^[\d\s().-]+$/.test(phoneNumber) && [8, 9].includes(digits.length)
    ? null
    : { belgianPhoneNumber: true };
};

const matchingPasswords: ValidatorFn = (control) => {
  const newPassword = control.get('newPassword')?.value;
  const confirmation = control.get('confirmNewPassword')?.value;
  return confirmation && newPassword !== confirmation ? { passwordMismatch: true } : null;
};

@Component({
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatCheckboxModule,
    MatDividerModule,
    MatExpansionModule,
    MatFormFieldModule,
    MatInputModule,
    MatIconModule,
    MatListModule,
    MatProgressSpinnerModule
  ],
  templateUrl: './account.component.html',
  styleUrl: '../../../styles/auth-pages.css'
})
export class AccountComponent implements OnInit {
  private readonly formBuilder = inject(FormBuilder).nonNullable;
  private readonly profileService = inject(ProfileService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly profile = signal<MemberProfile | null>(null);
  readonly loading = signal(true);
  readonly editingProfile = signal(false);
  readonly editingPassword = signal(false);
  readonly savingProfile = signal(false);
  readonly changingPassword = signal(false);
  readonly profileMessage = signal('');
  readonly profileError = signal('');
  readonly passwordMessage = signal('');
  readonly passwordError = signal('');

  readonly confirmPasswordErrorStateMatcher: ErrorStateMatcher = {
    isErrorState: (control, form) => {
      const mismatch = control?.parent?.hasError('passwordMismatch') ?? false;
      return !!control && (control.invalid || mismatch) && (control.touched || !!form?.submitted);
    }
  };

  readonly profileForm = this.formBuilder.group({
    firstName: ['', [Validators.required, Validators.maxLength(100)]],
    lastName: ['', [Validators.required, Validators.maxLength(100)]],
    birthDate: ['', Validators.required],
    address: ['', [Validators.required, Validators.minLength(5), Validators.maxLength(300)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
    phoneNumber: ['', [Validators.maxLength(24), belgianPhoneNumber]],
    smsContactConsent: [false]
  }, { validators: smsPhoneRequired });

  readonly passwordForm = this.formBuilder.group({
    currentPassword: ['', Validators.required],
    newPassword: ['', [
      Validators.required,
      Validators.minLength(12),
      Validators.pattern(/^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$/)
    ]],
    confirmNewPassword: ['', Validators.required]
  }, { validators: matchingPasswords });

  ngOnInit(): void {
    this.profileService.getProfile().subscribe({
      next: (profile) => {
        this.profile.set(profile);
        this.profileForm.setValue({
          firstName: profile.firstName,
          lastName: profile.lastName,
          birthDate: profile.birthDate,
          address: profile.address,
          email: profile.email,
          phoneNumber: this.localPhoneNumber(profile.phoneNumber),
          smsContactConsent: profile.smsContactConsent
        });
        this.loading.set(false);
      },
      error: (error: unknown) => {
        this.loading.set(false);
        if (error instanceof HttpErrorResponse && error.status === 401) {
          this.auth.logout();
          void this.router.navigate(['/connexion'], { queryParams: { redirectTo: '/compte' } });
          return;
        }
        this.profileError.set(getAuthErrorMessage(error, 'Votre profil n’a pas pu être chargé. Réessayez.'));
      }
    });
  }

  saveProfile(): void {
    this.profileMessage.set('');
    this.profileError.set('');
    this.profileForm.markAllAsTouched();
    if (this.profileForm.invalid || this.savingProfile()) return;

    const form = this.profileForm.getRawValue();
    const localPhoneNumber = form.phoneNumber.trim();
    this.savingProfile.set(true);
    this.profileService.updateProfile({
      ...form,
      phoneNumber: localPhoneNumber ? `+32 ${localPhoneNumber}` : null
    }).subscribe({
      next: (profile) => {
        this.profile.set(profile);
        this.auth.updateCurrentUser(profile);
        this.profileMessage.set('Votre profil a été mis à jour.');
        this.editingProfile.set(false);
        this.savingProfile.set(false);
      },
      error: (error: unknown) => {
        this.profileError.set(getAuthErrorMessage(error, 'La mise à jour du profil a échoué. Vérifiez les informations saisies.'));
        this.savingProfile.set(false);
      }
    });
  }

  startEditingProfile(): void {
    const profile = this.profile();
    if (!profile) return;

    this.profileForm.setValue({
      firstName: profile.firstName,
      lastName: profile.lastName,
      birthDate: profile.birthDate,
      address: profile.address,
      email: profile.email,
      phoneNumber: this.localPhoneNumber(profile.phoneNumber),
      smsContactConsent: profile.smsContactConsent
    });
    this.profileError.set('');
    this.profileMessage.set('');
    this.editingProfile.set(true);
  }

  goBack(): void {
    void this.router.navigateByUrl('/');
  }

  private localPhoneNumber(phoneNumber: string | null): string {
    return phoneNumber?.replace(/^\+32\s*/, '') ?? '';
  }

  cancelProfileEdit(): void {
    this.editingProfile.set(false);
    this.profileError.set('');
  }

  startEditingPassword(): void {
    this.passwordForm.reset();
    this.passwordError.set('');
    this.passwordMessage.set('');
    this.editingPassword.set(true);
  }

  cancelPasswordEdit(): void {
    this.passwordForm.reset();
    this.passwordError.set('');
    this.editingPassword.set(false);
  }

  changePassword(): void {
    this.passwordMessage.set('');
    this.passwordError.set('');
    this.passwordForm.markAllAsTouched();
    if (this.passwordForm.invalid || this.changingPassword()) return;

    this.changingPassword.set(true);
    this.profileService.changePassword(this.passwordForm.getRawValue()).subscribe({
      next: () => {
        this.passwordForm.reset();
        this.passwordMessage.set('Votre mot de passe a été modifié.');
        this.editingPassword.set(false);
        this.changingPassword.set(false);
      },
      error: (error: unknown) => {
        this.passwordError.set(getAuthErrorMessage(error, 'Le changement de mot de passe a échoué.'));
        this.changingPassword.set(false);
      }
    });
  }
}
