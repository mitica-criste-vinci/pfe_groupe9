import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCardModule } from '@angular/material/card';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';
import { AttendanceSession, AttendanceStatus } from '../../models/attendance.model';
import { sessionDate } from '../../models/session.model';
import { AttendanceService } from '../../services/attendance.service';

const localDateTime = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels', dateStyle: 'short', timeStyle: 'short'
});

@Component({
  selector: 'app-attendance',
  standalone: true,
  imports: [
    RouterLink,
    MatButtonModule,
    MatButtonToggleModule,
    MatCardModule,
    MatProgressSpinnerModule,
    MatTableModule
  ],
  templateUrl: './attendance.component.html',
  styleUrl: './attendance.component.css'
})
export class AttendanceComponent {
  private readonly service = inject(AttendanceService);
  private readonly sessionId = Number(inject(ActivatedRoute).snapshot.paramMap.get('sessionId'));

  readonly session = signal<AttendanceSession | null>(null);
  readonly attendance = signal<Record<number, AttendanceStatus | null>>({});
  private readonly savedAttendance = signal<Record<number, AttendanceStatus | null>>({});
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  readonly confirmation = signal<string | null>(null);
  readonly columns = ['participant', 'attendance'];

  readonly canSave = computed(() => {
    const session = this.session();
    const values = this.attendance();
    const saved = this.savedAttendance();
    return !!session
      && session.participants.length > 0
      && !this.saving()
      && session.participants.every(participant => values[participant.reservationId] !== null)
      && session.participants.some(participant =>
        values[participant.reservationId] !== saved[participant.reservationId]);
  });

  constructor() {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.confirmation.set(null);
    this.service.getParticipants(this.sessionId).subscribe({
      next: session => {
        const values = Object.fromEntries(session.participants.map(participant =>
          [participant.reservationId, participant.attendanceStatus]));
        this.session.set(session);
        this.attendance.set(values);
        this.savedAttendance.set(values);
        this.loading.set(false);
      },
      error: error => {
        this.error.set(this.errorMessage(error));
        this.loading.set(false);
      }
    });
  }

  setAttendance(reservationId: number, status: AttendanceStatus | undefined): void {
    if (!status) return;
    this.attendance.update(values => ({ ...values, [reservationId]: status }));
    this.confirmation.set(null);
  }

  save(): void {
    const session = this.session();
    if (!session || !this.canSave()) return;

    const statuses = this.attendance();
    this.saving.set(true);
    this.error.set(null);
    this.service.save(this.sessionId, {
      participants: session.participants.map(participant => ({
        reservationId: participant.reservationId,
        status: statuses[participant.reservationId]!
      }))
    }).subscribe({
      next: () => {
        const markedAt = new Date().toISOString();
        this.session.update(current => current ? {
          ...current,
          participants: current.participants.map(participant => ({
            ...participant,
            attendanceStatus: statuses[participant.reservationId],
            attendanceMarkedAtUtc: markedAt
          }))
        } : current);
        this.savedAttendance.set(statuses);
        this.confirmation.set('Les présences ont été enregistrées.');
        this.saving.set(false);
      },
      error: error => {
        this.error.set(this.errorMessage(error));
        this.saving.set(false);
      }
    });
  }

  date(startsAtUtc: string): string {
    return sessionDate(startsAtUtc);
  }

  markedAt(value: string | null): string | null {
    return value ? localDateTime.format(new Date(value)) : null;
  }

  private errorMessage(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      const message = error.error?.message;
      if (typeof message === 'string') return message;
      if (error.status === 401 || error.status === 403)
        return 'Accès refusé. Connectez-vous avec un compte étudiant.';
    }
    return 'Impossible de charger ou d’enregistrer les présences. Réessayez.';
  }
}
