import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { activityPages } from '../../config/activities';
import { AuthService } from '../../services/auth.service';

@Component({
  imports: [RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.css'
})
export class HomeComponent {
  readonly activities = activityPages;
  private readonly auth = inject(AuthService);
  /** Un client connecté voit d'abord ses raccourcis (« Mon espace »), un visiteur d'abord les activités. */
  readonly spaceFirst = computed(() => this.auth.user() !== null || !!this.auth.accessToken);
}
