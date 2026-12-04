import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ActivityPage } from '../../config/activities';

@Component({
  imports: [RouterLink],
  templateUrl: './activity-information.component.html',
  styleUrl: './activity-information.component.css'
})
export class ActivityInformationComponent {
  private readonly route = inject(ActivatedRoute);
  readonly activity = this.route.parent!.snapshot.data['activity'] as ActivityPage;
  readonly section = this.route.snapshot.routeConfig?.path;
}
