import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatMenuModule } from '@angular/material/menu';
import { MatToolbarModule } from '@angular/material/toolbar';
import { AuthService } from '../../../services/auth.service';
import { activityPages } from '../../../config/activities';

@Component({
  selector: 'app-site-header',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, MatButtonModule, MatMenuModule, MatToolbarModule],
  templateUrl: './site-header.component.html',
  styleUrl: './site-header.component.css'
})
export class SiteHeaderComponent {
  readonly auth = inject(AuthService);
  readonly activityPages = activityPages;
  readonly isManager = computed(() => this.auth.user()?.roles.includes('Gestionnaire') ?? false);
  readonly isStaff = computed(() => this.auth.user()?.roles.some(role => role === 'Etudiant' || role === 'Gestionnaire') ?? false);
  private readonly router = inject(Router);

  logout(): void {
    this.auth.logout();
    void this.router.navigateByUrl('/');
  }
}
