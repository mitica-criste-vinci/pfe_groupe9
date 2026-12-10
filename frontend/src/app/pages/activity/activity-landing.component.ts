import { Component, inject } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subject, catchError, map, of, startWith, switchMap } from 'rxjs';
import { WeeklyScheduleComponent } from '../../components/weekly-schedule/weekly-schedule.component';
import { ActivityPage, Presentation, withArticle } from '../../config/activities';
import { ActivitiesService } from '../../services/activities.service';
import { formatDate, futureDate } from '../../utils/billing-format';

@Component({
  imports: [NgTemplateOutlet, RouterLink, WeeklyScheduleComponent],
  templateUrl: './activity-landing.component.html',
  styleUrl: './activity-landing.component.css'
})
export class ActivityLandingComponent {
  // Page publique, ou aperçu du gestionnaire (brouillon, activité fermée).
  private readonly data = inject(ActivatedRoute).snapshot.data;
  readonly activity = (this.data['activity'] ?? this.data['preview']?.page) as ActivityPage;
  readonly presentation: Presentation = this.activity.presentation;
  readonly withArticle = withArticle;
  readonly futureDate = futureDate;
  readonly formatDate = formatDate;
  private readonly service = inject(ActivitiesService);
  readonly retry = new Subject<void>();
  readonly state = toSignal(this.retry.pipe(
    startWith(undefined),
    switchMap(() => this.service.getById(this.activity.id).pipe(
      map(activity => ({ kind: 'ready' as const, activity })),
      catchError(() => of({ kind: 'error' as const })),
      startWith({ kind: 'loading' as const })
    ))
  ), { requireSync: true });
}
