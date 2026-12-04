import { Component, inject } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ActivityPage } from '../../config/activities';

@Component({
  imports: [RouterLink],
  templateUrl: './activity-information.component.html',
  styles: `
    p { max-width: 58ch; font-size: 1.15rem; line-height: 1.65; }
    a { display: inline-block; padding: .85rem 1.1rem; border-radius: var(--corner-control);
        background: var(--accent-soft); color: var(--accent-ink); font-weight: 700; }
  `
})
export class ActivityInformationComponent {
  private readonly route = inject(ActivatedRoute);
  readonly activity = this.route.parent!.snapshot.data['activity'] as ActivityPage;
  readonly section = this.route.snapshot.routeConfig?.path;
}
