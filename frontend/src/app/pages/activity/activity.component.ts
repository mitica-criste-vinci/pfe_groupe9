import { Component, inject, signal } from '@angular/core';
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
    { path: 'reservation', label: 'Réservation' }
  ];
  /** Toutes les formules sont sur une seule page, ouverte à la section de cette activité. */
  readonly plansFragment = this.activity.slug;
  /** The water decoration is only shown behind the Présentation tab. */
  readonly onPresentation = signal(false);

  linkActiveChange(path: string, isActive: boolean): void {
    if (path === './') this.onPresentation.set(isActive);
  }
}
