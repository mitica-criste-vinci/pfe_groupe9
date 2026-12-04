import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatToolbarModule } from '@angular/material/toolbar';
import { AuthService } from '../../../services/auth.service';
import { activityPages } from '../../../config/activities';

@Component({
  selector: 'app-site-header',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, MatButtonModule, MatToolbarModule],
  templateUrl: './site-header.component.html',
  styleUrl: './site-header.component.css'
})
export class SiteHeaderComponent {
  readonly auth = inject(AuthService);
<<<<<<< HEAD
  readonly activities = [
    { code: 'aquabike', name: 'Aquabike' },
    { code: 'aquagym', name: 'Aquagym' },
    { code: 'aquapower', name: 'Aquapower' }
  ];
=======
  readonly activityPages = activityPages;
>>>>>>> origin/dev
  private readonly router = inject(Router);

  logout(): void {
    this.auth.logout();
    void this.router.navigateByUrl('/');
  }
}
