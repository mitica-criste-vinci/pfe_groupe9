import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ActivityPage } from '../../config/activities';

@Component({
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './activity.component.html',
  styleUrl: './activity.component.css'
})
export class ActivityComponent {
  readonly activity = inject(ActivatedRoute).snapshot.data['activity'] as ActivityPage;
  readonly links = [
    { path: './', label: 'Présentation' },
    { path: 'calendrier', label: 'Calendrier des séances' },
    { path: 'reservation', label: 'Réservation' },
    { path: 'abonnement', label: 'Abonnement' }
  ];
}
