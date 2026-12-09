import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { MatBadgeModule } from '@angular/material/badge';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatToolbarModule } from '@angular/material/toolbar';
import { activityPages } from '../../../config/activities';
import { AuthService } from '../../../services/auth.service';
import { NotificationService } from '../../../services/notification.service';

@Component({
  selector: 'app-site-header',
  standalone: true,
  imports: [DatePipe, RouterLink, RouterLinkActive, MatBadgeModule, MatButtonModule, MatIconModule, MatMenuModule, MatToolbarModule],
  templateUrl: './site-header.component.html',
  styleUrl: './site-header.component.css'
})
export class SiteHeaderComponent {
  readonly activities = activityPages;
  readonly auth = inject(AuthService);
  readonly notifications = inject(NotificationService);
  readonly isManager = computed(() => this.auth.user()?.roles.includes('Gestionnaire') ?? false);
  readonly isStaff = computed(() => this.auth.user()?.roles.some(role => role === 'Etudiant' || role === 'Gestionnaire') ?? false);
  /** Menu replié des petits écrans. */
  readonly menuOpen = signal(false);
  readonly showClientLinks = computed(() => !this.isStaff() && this.auth.user()?.roles.includes('Client') === true);
  private readonly router = inject(Router);

  constructor() {
    effect(() => {
      if (this.auth.user()) this.notifications.startPolling();
      else this.notifications.stopPolling();
    });
  }

  logout(): void {
    this.auth.logout();
    void this.router.navigateByUrl('/');
  }
}
