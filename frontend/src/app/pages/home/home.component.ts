<<<<<<< HEAD
import { Component, OnInit, inject, signal } from '@angular/core';
import { HomeApiService } from '../../services/home-api.service';
import { RouterLink } from '@angular/router';
import { Activity } from '../../models/session.model';
import { SessionsService } from '../../services/sessions.service';
=======
import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
import { ActivityPage } from '../../config/activities';
import { SessionsService } from '../../services/sessions.service';
import { Session, isCancelled, remainingPlaces } from '../../models/session.model';

const venueTimeZone = 'Europe/Brussels';
const localDate = new Intl.DateTimeFormat('sv-SE', {
  timeZone: venueTimeZone, year: 'numeric', month: '2-digit', day: '2-digit'
});
const localTime = new Intl.DateTimeFormat('fr-BE', {
  timeZone: venueTimeZone, hour: '2-digit', minute: '2-digit', hourCycle: 'h23'
});
const monthName = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'UTC', month: 'long', year: 'numeric'
});
const dayName = new Intl.DateTimeFormat('fr-BE', { timeZone: 'UTC', dateStyle: 'full' });

function offsetMonth(month: Date, offset: number): Date {
  return new Date(Date.UTC(month.getUTCFullYear(), month.getUTCMonth() + offset, 1));
}

function dateKey(date: Date): string {
  return date.toISOString().slice(0, 10);
}

interface CalendarDay {
  key: string;
  number: number;
  label: string;
  inMonth: boolean;
  sessions: Session[];
}

type ScheduleState =
  | { kind: 'loading' }
  | { kind: 'ready'; sessions: Session[] }
  | { kind: 'error' };
>>>>>>> origin/dev

@Component({
  standalone: true,
  imports: [RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.css'
})
<<<<<<< HEAD
export class HomeComponent implements OnInit {
  private readonly api = inject(HomeApiService);
  private readonly sessionsApi = inject(SessionsService);
  readonly status = signal('Connexion à l’API…');
  readonly activities = signal<Activity[]>([]);
  readonly error = signal('');
=======
export class HomeComponent {
  private readonly sessionsService = inject(SessionsService);
  private readonly refresh = signal(0);
  readonly activity = inject(ActivatedRoute).snapshot.data['activity'] as ActivityPage | undefined;
  readonly today = localDate.format(new Date());
  private readonly currentMonth = new Date(`${this.today.slice(0, 7)}-01T00:00:00Z`);
  readonly month = signal(this.currentMonth);
  readonly monthLabel = computed(() => monthName.format(this.month()));
  readonly weekdays = ['Lundi', 'Mardi', 'Mercredi', 'Jeudi', 'Vendredi', 'Samedi', 'Dimanche'];
  private readonly request = computed(() => ({ month: this.month(), refresh: this.refresh() }));
>>>>>>> origin/dev

  readonly state = toSignal(toObservable(this.request).pipe(
    switchMap(({ month }) => this.sessionsService.list({
      startDateInclusive: dateKey(month),
      endDateExclusive: dateKey(offsetMonth(month, 1))
    }, this.activity?.id).pipe(
      map((sessions): ScheduleState => ({ kind: 'ready', sessions })),
      catchError(() => of<ScheduleState>({ kind: 'error' })),
      startWith<ScheduleState>({ kind: 'loading' })
    ))
  ), { initialValue: { kind: 'loading' } as ScheduleState });

  readonly weeks = computed(() => {
    const month = this.month();
    const year = month.getUTCFullYear();
    const monthIndex = month.getUTCMonth();
    const firstWeekday = (month.getUTCDay() + 6) % 7;
    const daysInMonth = new Date(Date.UTC(year, monthIndex + 1, 0)).getUTCDate();
    const state = this.state();
    const sessionsByDate = new Map<string, Session[]>();

    if (state.kind === 'ready') {
      for (const session of state.sessions) {
        const key = localDate.format(new Date(session.startsAtUtc));
        const sessions = sessionsByDate.get(key);
        if (sessions) sessions.push(session);
        else sessionsByDate.set(key, [session]);
      }
    }

<<<<<<< HEAD
    this.sessionsApi.listActivities().subscribe({
      next: (activities) => this.activities.set(activities),
      error: () => this.error.set('Les activités n’ont pas pu être chargées.')
    });
=======
    return Array.from({ length: Math.ceil((firstWeekday + daysInMonth) / 7) }, (_, week) =>
      Array.from({ length: 7 }, (_, weekday): CalendarDay => {
        const date = new Date(Date.UTC(year, monthIndex, 1 - firstWeekday + week * 7 + weekday));
        const key = dateKey(date);
        return {
          key,
          number: date.getUTCDate(),
          label: dayName.format(date),
          inMonth: date.getUTCMonth() === monthIndex,
          sessions: sessionsByDate.get(key) ?? []
        };
      })
    );
  });

  moveMonth(offset: number): void {
    this.month.update(month => offsetMonth(month, offset));
  }

  showCurrentMonth(): void {
    this.month.set(this.currentMonth);
  }

  retry(): void {
    this.refresh.update(value => value + 1);
  }

  time(session: Session): string {
    return localTime.format(new Date(session.startsAtUtc));
  }

  availability(session: Session): string {
    if (isCancelled(session)) return 'Annulée';
    const places = remainingPlaces(session);
    if (places === 0) return 'Complet';
    return places === 1 ? '1 place' : `${places} places`;
  }

  unavailable(session: Session): boolean {
    return isCancelled(session) || remainingPlaces(session) === 0;
>>>>>>> origin/dev
  }
}
