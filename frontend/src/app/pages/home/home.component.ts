import { Component, OnInit, inject, signal } from '@angular/core';
import { HomeApiService } from '../../services/home-api.service';
import { RouterLink } from '@angular/router';
import { Activity } from '../../models/session.model';
import { SessionsService } from '../../services/sessions.service';

@Component({
  standalone: true,
  imports: [RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.css'
})
export class HomeComponent implements OnInit {
  private readonly api = inject(HomeApiService);
  private readonly sessionsApi = inject(SessionsService);
  readonly status = signal('Connexion à l’API…');
  readonly activities = signal<Activity[]>([]);
  readonly error = signal('');

  ngOnInit(): void {
    this.api.getHealth().subscribe({
      next: (health) => this.status.set(`${health.message} Base de données ${health.database}.`),
      error: () => {
        this.status.set('');
        this.error.set('Impossible de joindre l’API. Vérifiez qu’elle est démarrée sur le port 5080.');
      }
    });

    this.sessionsApi.listActivities().subscribe({
      next: (activities) => this.activities.set(activities),
      error: () => this.error.set('Les activités n’ont pas pu être chargées.')
    });
  }
}
