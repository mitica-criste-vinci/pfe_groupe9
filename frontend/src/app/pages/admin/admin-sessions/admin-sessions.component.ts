import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
import { activityPages } from '../../../config/activities';
import { Session, isCancelled, sessionDate } from '../../../models/session.model';
import { SessionsService } from '../../../services/sessions.service';

const horizonDays = 14;
const localDate = new Intl.DateTimeFormat('sv-SE', {
  timeZone: 'Europe/Brussels', year: 'numeric', month: '2-digit', day: '2-digit'
});

function addDays(isoDate: string, days: number): string {
  const date = new Date(`${isoDate}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

type ListState =
  | { kind: 'loading' }
  | { kind: 'ready'; sessions: Session[] }
  | { kind: 'error' };

@Component({
  selector: 'app-admin-sessions',
  standalone: true,
  imports: [RouterLink, MatButtonModule, MatCardModule, MatFormFieldModule, MatSelectModule, MatTableModule],
  templateUrl: './admin-sessions.component.html',
  styleUrl: './admin-sessions.component.css'
})
export class AdminSessionsComponent {
  private readonly sessionsService = inject(SessionsService);
  private readonly router = inject(Router);
  private readonly refresh = signal(0);

  readonly horizon = horizonDays;
  readonly activities = activityPages;
  readonly activityId = signal(0);
  readonly date = sessionDate;
  readonly columns = ['date', 'activity', 'coach', 'places', 'status'];
  private readonly from = localDate.format(new Date());
  private readonly to = addDays(this.from, horizonDays);
  private readonly request = computed(() => ({ activityId: this.activityId(), refresh: this.refresh() }));

  readonly state = toSignal(toObservable(this.request).pipe(
    switchMap(({ activityId }) => this.sessionsService.list(
      { startDateInclusive: this.from, endDateExclusive: this.to },
      activityId || undefined
    ).pipe(
      map((sessions): ListState => ({ kind: 'ready', sessions })),
      catchError(() => of<ListState>({ kind: 'error' })),
      startWith<ListState>({ kind: 'loading' })
    ))
  ), { initialValue: { kind: 'loading' } as ListState });

  places(session: Session): string {
    return `${session.reservedCount} / ${session.capacity}`;
  }

  statusLabel(session: Session): string {
    if (isCancelled(session)) return 'Annulée';
    return session.reservedCount >= session.capacity ? 'Complète' : 'Ouverte';
  }

  open(session: Session): void {
    void this.router.navigate(['/admin/seances', session.id]);
  }

  retry(): void {
    this.refresh.update(value => value + 1);
  }
}