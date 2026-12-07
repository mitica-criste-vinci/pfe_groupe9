import { Injectable, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class ScheduleViewService {
  readonly calendarVisible = signal(false);
}
