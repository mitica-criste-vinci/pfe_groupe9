import { Component, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTableModule } from '@angular/material/table';
import { catchError, combineLatest, map, of, startWith, switchMap } from 'rxjs';
import { Participant, SessionParticipants } from '../../../models/admin.models';
import { sessionDate } from '../../../models/session.model';
import { AdminService } from '../../../services/admin.service';
import {
  AddParticipantDialogComponent,
  AddParticipantDialogData
} from '../add-participant-dialog/add-participant-dialog.component';
import {
  RemoveParticipantDialogComponent,
  RemoveParticipantDialogData,
  RemoveParticipantDialogResult
} from '../remove-participant-dialog/remove-participant-dialog.component';
import {
  CancelClientReservationDialogComponent,
  CancelClientReservationDialogData
} from '../cancel-client-reservation-dialog/cancel-client-reservation-dialog.component';
import {
  CancelSessionDialogComponent,
  CancelSessionDialogData
} from '../cancel-session-dialog/cancel-session-dialog.component';

@Component({
  selector: 'app-session-participants',
  standalone: true,
  imports: [RouterLink, MatButtonModule, MatCardModule, MatTableModule],
  templateUrl: './session-participants.component.html',
  styleUrl: './session-participants.component.css'
})
export class SessionParticipantsComponent {
  private readonly adminService = inject(AdminService);
  private readonly route = inject(ActivatedRoute);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly refresh = signal(0);

  readonly busy = signal(false);
  readonly date = sessionDate;
  readonly columns = ['name', 'email', 'payment', 'attendance', 'actions'];

  readonly state = toSignal(
    combineLatest([this.route.paramMap, toObservable(this.refresh)]).pipe(
      switchMap(([params]) => {
        const id = Number(params.get('id'));
        if (!Number.isSafeInteger(id) || id <= 0) {
          return of({ kind: 'error' as const, message: 'Cette séance est introuvable.' });
        }
        return this.adminService.getSessionParticipants(id).pipe(
          map(data => ({ kind: 'ready' as const, data })),
          catchError((error: HttpErrorResponse) => of({
            kind: 'error' as const,
            message: error.status === 404 ? 'Cette séance est introuvable.' : 'Impossible de charger les participants.'
          })),
          startWith({ kind: 'loading' as const })
        );
      })
    ),
    { initialValue: { kind: 'loading' as const } }
  );

  paymentLabel(participant: Participant): string {
    switch (participant.paymentMethod?.toLowerCase()) {
      case 'subscription': return 'Abonnement';
      case 'cash': return 'Espèces';
      case 'online': return 'En ligne';
      case undefined: return 'Aucun paiement';
      default: return participant.paymentMethod ?? 'Aucun paiement';
    }
  }

  add(session: SessionParticipants): void {
    const dialogRef = this.dialog.open<AddParticipantDialogComponent, AddParticipantDialogData, boolean>(
      AddParticipantDialogComponent,
      {
        width: '520px',
        data: { sessionId: session.sessionId, sessionLabel: this.date(session.startsAtUtc) }
      });

    dialogRef.afterClosed().subscribe(added => {
      if (!added) return;
      this.snackBar.open('Participant ajouté.', 'OK', { duration: 4000 });
      this.refresh.update(value => value + 1);
    });
  }

  remove(session: SessionParticipants, participant: Participant): void {
    const dialogRef = this.dialog.open<
      RemoveParticipantDialogComponent, RemoveParticipantDialogData, RemoveParticipantDialogResult
    >(RemoveParticipantDialogComponent, {
      data: {
        participantName: `${participant.firstName} ${participant.lastName}`,
        sessionLabel: this.date(session.startsAtUtc),
        usesSubscription: participant.paymentMethod?.toLowerCase() === 'subscription'
      }
    });

    dialogRef.afterClosed().subscribe(result => {
      if (!result) return;
      this.busy.set(true);
      this.adminService.removeParticipant(participant.reservationId, result.restoreCredit).subscribe({
        next: () => {
          this.busy.set(false);
          this.snackBar.open('Participant retiré.', 'OK', { duration: 4000 });
          this.refresh.update(value => value + 1);
        },
        error: (error: HttpErrorResponse) => {
          this.busy.set(false);
          const alreadyRemoved = error.status === 409;
          this.snackBar.open(
            alreadyRemoved ? 'Ce participant a déjà été retiré.' : 'Impossible de retirer ce participant.',
            'OK', { duration: 6000 });
          if (alreadyRemoved) this.refresh.update(value => value + 1);
        }
      });
    });
  }

  isCancelled(session: SessionParticipants): boolean {
    return ['cancelled', 'canceled'].includes(session.status.toLowerCase());
  }

  cancelSession(session: SessionParticipants): void {
    const dialogRef = this.dialog.open<CancelSessionDialogComponent, CancelSessionDialogData, string>(
      CancelSessionDialogComponent,
      {
        width: '520px',
        data: {
          activityName: session.activityName,
          sessionLabel: this.date(session.startsAtUtc),
          participantCount: session.participants.length
        }
      });

    dialogRef.afterClosed().subscribe(reason => {
      if (!reason) return;
      this.busy.set(true);
      this.adminService.cancelSession(session.sessionId, reason).subscribe({
        next: result => {
          this.busy.set(false);
          this.snackBar.open(
            `Séance annulée. ${result.affectedReservations} réservation(s) annulée(s), clients prévenus.`,
            'OK', { duration: 6000 });
          this.refresh.update(value => value + 1);
        },
        error: (error: HttpErrorResponse) => {
          this.busy.set(false);
          const message = (error.error as { message?: string } | null)?.message
            ?? 'Impossible d’annuler cette séance.';
          this.snackBar.open(message, 'OK', { duration: 6000 });
          if (error.status === 409) this.refresh.update(value => value + 1);
        }
      });
    });
  }

  cancelReservation(session: SessionParticipants, participant: Participant): void {
    if (!participant.userId) return;

    const dialogRef = this.dialog.open<
      CancelClientReservationDialogComponent, CancelClientReservationDialogData, boolean
    >(CancelClientReservationDialogComponent, {
      data: {
        participantName: `${participant.firstName} ${participant.lastName}`,
        sessionLabel: this.date(session.startsAtUtc),
        usesSubscription: participant.paymentMethod?.toLowerCase() === 'subscription',
        partySize: participant.partySize
      }
    });

    dialogRef.afterClosed().subscribe(confirmed => {
      if (confirmed !== true) return;
      this.busy.set(true);
      this.adminService.cancelClientReservation(participant.reservationId).subscribe({
        next: () => {
          this.busy.set(false);
          this.snackBar.open('Réservation annulée.', 'OK', { duration: 4000 });
          this.refresh.update(value => value + 1);
        },
        error: (error: HttpErrorResponse) => {
          this.busy.set(false);
          const message = (error.error as { message?: string } | null)?.message
            ?? 'Impossible d’annuler cette réservation.';
          this.snackBar.open(message, 'OK', { duration: 6000 });
          if (error.status === 409) this.refresh.update(value => value + 1);
        }
      });
    });
  }
}