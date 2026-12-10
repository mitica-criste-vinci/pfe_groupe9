import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../services/auth.service';
import { HttpErrorResponse } from '@angular/common/http';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
import { activityPages } from '../../../config/activities';
import { Session, unavailableSessionLabel, isCancelled, sessionDate } from '../../../models/session.model';
import { AdminService } from '../../../services/admin.service';
import { SessionsService } from '../../../services/sessions.service';
import {
  CancelSessionDialogComponent,
  CancelSessionDialogData
} from '../cancel-session-dialog/cancel-session-dialog.component';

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
  private readonly adminService = inject(AdminService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly router = inject(Router);
  private readonly refresh = signal(0);
  readonly cancellingSessionId = signal<number | null>(null);

  readonly horizon = horizonDays;
  readonly activities = activityPages;
  /** Depuis la caisse, `?activite=<id>` ouvre la liste sur l'activité que le client vient d'acheter. */
  readonly activityId = signal(Number(inject(ActivatedRoute).snapshot.queryParamMap.get('activite')) || 0);
  /** L'étudiant inscrit et retire des participants ; seul le gestionnaire annule une séance. */
  readonly isManager = inject(AuthService).isManager;
  readonly date = sessionDate;
  readonly columns = ['date', 'activity', 'coach', 'places', 'status', ...(this.isManager() ? ['actions'] : [])];
  private readonly from = localDate.format(new Date());
  private readonly to = addDays(this.from, horizonDays);
  readonly isCancelled = isCancelled;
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
    const label = unavailableSessionLabel(session);
    if (label) return label;
    return session.reservedCount >= session.capacity ? 'Complète' : 'Ouverte';
  }

  open(session: Session): void {
    void this.router.navigate(['/admin/seances', session.id]);
  }

  cancelSession(session: Session): void {
    if (isCancelled(session) || this.cancellingSessionId() !== null) return;

    const data: CancelSessionDialogData = {
      activityName: session.activityName,
      sessionLabel: this.date(session.startsAtUtc)
    };
    this.dialog.open<CancelSessionDialogComponent, CancelSessionDialogData, string>(
      CancelSessionDialogComponent,
      { data, width: 'min(480px, calc(100vw - 32px))' }
    ).afterClosed().subscribe(reason => {
      if (!reason) return;

      this.cancellingSessionId.set(session.id);
      this.adminService.cancelSession(session.id, reason).subscribe({
        next: () => {
          this.cancellingSessionId.set(null);
          this.snackBar.open('Séance annulée. Les clients inscrits seront informés.', 'OK', { duration: 5000 });
          this.retry();
        },
        error: (error: unknown) => {
          this.cancellingSessionId.set(null);
          const message = error instanceof HttpErrorResponse
            && typeof error.error?.message === 'string'
            ? error.error.message
            : 'Impossible d’annuler cette séance.';
          this.snackBar.open(message, 'OK', { duration: 6000 });
        }
      });
    });
  }

  retry(): void {
    this.refresh.update(value => value + 1);
  }
}
