import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class ScheduleViewService {
  readonly calendarVisible = signal(false);
  /** Activité choisie dans le filtre du calendrier général (null = toutes). Gardée pendant la visite. */
  readonly activityFilter = signal<number | null>(null);
}
