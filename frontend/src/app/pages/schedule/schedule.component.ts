import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, distinctUntilChanged, forkJoin, map, of, startWith, switchMap } from 'rxjs';
import { ActivityPage, activityPages } from '../../config/activities';
import { ScheduleViewService } from '../../services/schedule-view.service';
import { SessionsService } from '../../services/sessions.service';
import { ClosurePeriod } from '../../models/closure-period.models';
import { Session, bookingCutoffReached, isCancelled, remainingPlaces } from '../../models/session.model';
import { AuthService } from '../../services/auth.service';
import { ClosurePeriodsService } from '../../services/closure-periods.service';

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
  closures: ClosurePeriod[];
}

type ScheduleState =
  | { kind: 'loading' }
  | { kind: 'ready'; sessions: Session[] }
  | { kind: 'error' };

type ClosureState =
  | { kind: 'loading' }
  | { kind: 'ready'; periods: ClosurePeriod[] }
  | { kind: 'error' };

@Component({
  standalone: true,
  imports: [RouterLink, NgTemplateOutlet],
  templateUrl: './schedule.component.html',
  styleUrl: './schedule.component.css'
})
export class ScheduleComponent {
  private readonly sessionsService = inject(SessionsService);
  private readonly closurePeriodsService = inject(ClosurePeriodsService);
  private readonly auth = inject(AuthService);
  private readonly refresh = signal(0);
  readonly activity = inject(ActivatedRoute).snapshot.data['activity'] as ActivityPage | undefined;
  readonly today = localDate.format(new Date());
  readonly isStudent = computed(() => this.auth.user()?.roles.includes('Etudiant') ?? false);
  /** Le personnel n’achète ni ne réserve pour lui-même : il inscrit un client depuis la gestion des séances. */
  readonly isStaff = this.auth.isStaff;
  private readonly currentMonth = new Date(`${this.today.slice(0, 7)}-01T00:00:00Z`);
  private readonly view = inject(ScheduleViewService);
  readonly calendarVisible = this.view.calendarVisible;
  readonly activities = activityPages;
  /** Filtre par activité du calendrier général (sans effet sur le calendrier d’une activité). */
  readonly activityFilter = this.view.activityFilter;
  /** Les jours déjà passés du mois en cours sont repliés par défaut. */
  readonly showPast = signal(false);
  readonly month = signal(this.currentMonth);
  readonly monthLabel = computed(() => monthName.format(this.month()));
  readonly weekdays = ['Lundi', 'Mardi', 'Mercredi', 'Jeudi', 'Vendredi', 'Samedi', 'Dimanche'];
  private readonly request = computed(() => ({
    month: this.month(),
    activityId: this.activity?.id ?? this.activityFilter() ?? undefined,
    refresh: this.refresh()
  }));

  readonly state = toSignal(toObservable(this.request).pipe(
    switchMap(({ month, activityId }) => this.sessionsService.list({
      startDateInclusive: dateKey(month),
      endDateExclusive: dateKey(offsetMonth(month, 1))
    }, activityId).pipe(
      map((sessions): ScheduleState => ({ kind: 'ready', sessions })),
      catchError(() => of<ScheduleState>({ kind: 'error' })),
      startWith<ScheduleState>({ kind: 'loading' })
    ))
  ), { initialValue: { kind: 'loading' } as ScheduleState });

  readonly closureState = toSignal(toObservable(this.month).pipe(
    map(month => month.getUTCFullYear()),
    distinctUntilChanged(),
    switchMap(year => {
      const years = [year - 1, year, year + 1]
        .filter(candidate => candidate >= 1900 && candidate <= 9998);
      return forkJoin(years.map(candidate => this.closurePeriodsService.listForYear(candidate))).pipe(
        map(periodLists => {
          const periods = new Map<number, ClosurePeriod>();
          for (const period of periodLists.flat()) periods.set(period.id, period);
          return { kind: 'ready', periods: [...periods.values()] } as ClosureState;
        }),
        catchError(() => of<ClosureState>({ kind: 'error' })),
        startWith<ClosureState>({ kind: 'loading' })
      );
    })
  ), { initialValue: { kind: 'loading' } as ClosureState });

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

    return Array.from({ length: Math.ceil((firstWeekday + daysInMonth) / 7) }, (_, week) =>
      Array.from({ length: 7 }, (_, weekday): CalendarDay => {
        const date = new Date(Date.UTC(year, monthIndex, 1 - firstWeekday + week * 7 + weekday));
        const key = dateKey(date);
        return {
          key,
          number: date.getUTCDate(),
          label: dayName.format(date),
          inMonth: date.getUTCMonth() === monthIndex,
          sessions: sessionsByDate.get(key) ?? [],
          closures: this.closuresForDay(key)
        };
      })
    );
  });

  readonly daysOfMonth = computed(() => this.weeks().flat().filter(day => day.inMonth));

  readonly isCurrentMonth = computed(() => dateKey(this.month()) === dateKey(this.currentMonth));

  /** Jours affichés dans la liste : seulement ceux qui ont des séances ou une fermeture, à partir d’aujourd’hui. */
  readonly agendaDays = computed(() => this.daysOfMonth().filter(day =>
    (day.sessions.length > 0 || day.closures.length > 0)
    && (this.showPast() || !this.isCurrentMonth() || day.key >= this.today)));

  readonly hiddenPastDays = computed(() => this.showPast() || !this.isCurrentMonth()
    ? 0
    : this.daysOfMonth().filter(day => day.key < this.today && day.sessions.length > 0).length);

  toggleView(): void {
    this.calendarVisible.update(visible => !visible);
  }

  moveMonth(offset: number): void {
    this.month.update(month => offsetMonth(month, offset));
  }

  filterBy(activityId: number | null): void {
    this.activityFilter.set(activityId);
  }

  /** Revient au mois en cours, replie les jours passés et fait défiler jusqu’à aujourd’hui. */
  showToday(): void {
    this.month.set(this.currentMonth);
    this.showPast.set(false);
    this.scrollToToday();
  }

  private scrollToToday(attempt = 0): void {
    setTimeout(() => {
      const target = document.querySelector<HTMLElement>('.calendar td.today, .agenda');
      if (target && this.state().kind === 'ready') target.scrollIntoView({ behavior: 'smooth', block: 'start' });
      else if (attempt < 20) this.scrollToToday(attempt + 1);
    }, 100);
  }

  retry(): void {
    this.refresh.update(value => value + 1);
  }

  time(session: Session): string {
    return localTime.format(new Date(session.startsAtUtc));
  }

  availability(session: Session): string {
    const closure = this.closureForSession(session);
    if (closure) return `Fermé · ${closure.reason}`;
    if (isCancelled(session)) return 'Annulée';
    if (bookingCutoffReached(session.startsAtUtc)) return 'Délai de réservation dépassé';
    const places = remainingPlaces(session);
    if (places === 0) return 'Complet';
    return places === 1 ? '1 place' : `${places} places`;
  }

  readonly remainingPlaces = remainingPlaces;

  bookingStatus(session: Session): 'unavailable' | 'overdue' | null {
    if (this.closureForSession(session) || isCancelled(session)) return 'unavailable';
    return bookingCutoffReached(session.startsAtUtc) ? 'overdue' : null;
  }

  canTakeAttendance(session: Session): boolean {
    return this.isStudent()
      && this.closureForSession(session) === undefined
      && !isCancelled(session)
      && localDate.format(new Date(session.startsAtUtc)) === this.today;
  }

  private closuresForDay(dayKey: string): ClosurePeriod[] {
    const state = this.closureState();
    if (state.kind !== 'ready') return [];
    return state.periods.filter(period => {
      const start = localDate.format(new Date(period.startsAtUtc));
      const endExclusive = localDate.format(new Date(period.endsAtUtc));
      return dayKey >= start && dayKey < endExclusive;
    });
  }

  private closureForSession(session: Session): ClosurePeriod | undefined {
    return this.closuresForDay(localDate.format(new Date(session.startsAtUtc)))[0];
  }
}
