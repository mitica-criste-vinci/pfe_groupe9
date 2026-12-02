import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { AuthUser } from '../../../../core/auth/auth.models';
import { AuthService } from '../../../../core/auth/auth.service';

@Component({
  standalone: true,
  imports: [MatCardModule, MatProgressSpinnerModule],
  templateUrl: './account.component.html',
  styleUrl: '../../styles/auth-pages.css'
})
export class AccountComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly user = signal<AuthUser | null>(null);
  readonly loading = signal(true);
  readonly errorMessage = signal('');

  ngOnInit(): void {
    this.auth.getProfile().subscribe({
      next: (user) => this.user.set(user),
      error: (error: unknown) => {
        this.loading.set(false);
        if (error instanceof HttpErrorResponse && error.status === 401) {
          this.auth.logout();
          void this.router.navigate(['/connexion'], { queryParams: { redirectTo: '/compte' } });
          return;
        }
        this.errorMessage.set('Votre profil n’a pas pu être chargé. Vérifiez la connexion à l’API et réessayez.');
      },
      complete: () => this.loading.set(false)
    });
  }
}
