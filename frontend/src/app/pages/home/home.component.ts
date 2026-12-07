import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { activityPages } from '../../config/activities';

@Component({
  imports: [RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.css'
})
export class HomeComponent {
  readonly shortcuts = [
    { title: 'Mon abonnement', path: 'abonnement' },
    { title: 'Mes réservations', path: 'reservation' }
  ];
  readonly activities = activityPages;
}
