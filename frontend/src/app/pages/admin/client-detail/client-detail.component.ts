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
import { ClientSubscription } from '../../../models/admin.models';
import { sessionDate } from '../../../models/session.model';
import { AdminService } from '../../../services/admin.service';
import {
  ExtendSubscriptionDialogComponent,
  ExtendSubscriptionDialogData,
  ExtendSubscriptionDialogResult
} from '../extend-subscription-dialog/extend-subscription-dialog.component';
import {
  AdjustCreditsDialogComponent,
  AdjustCreditsDialogData,
  AdjustCreditsDialogResult
} from '../adjust-credits-dialog/adjust-credits-dialog.component';
import { Adjustment } from '../../../models/manage.models';
import { ManageService } from '../../../services/manage.service';
import { adjustmentReasonLabels, formatDateTime } from '../../../utils/billing-format';

const dayFormatter = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels',
  dateStyle: 'long'
});

@Component({
  selector: 'app-client-detail',
  standalone: true,
  imports: [RouterLink, MatButtonModule, MatCardModule, MatTableModule],
  templateUrl: './client-detail.component.html',
  styleUrl: './client-detail.component.css'
})
export class ClientDetailComponent {
  private readonly adminService = inject(AdminService);
  private readonly manageService = inject(ManageService);
  private readonly route = inject(ActivatedRoute);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly refresh = signal(0);

  readonly busy = signal(false);
  readonly sessionDate = sessionDate;
  readonly subscriptionColumns = ['plan', 'activity', 'period', 'credits', 'status', 'actions'];
  readonly reservationColumns = ['date', 'activity', 'link'];
  readonly reasonLabels = adjustmentReasonLabels;
  readonly formatDateTime = formatDateTime;

  /** « 0470 12 34 56 » → « 0470123456 » pour le lien tel: (le « + » international est gardé). */
  telLink(phone: string): string {
    return phone.replace(/[^\d+]/g, '');
  }

  readonly journal = toSignal(
    combineLatest([this.route.paramMap, toObservable(this.refresh)]).pipe(
      switchMap(([params]) => {
        const id = params.get('id');
        return id ? this.manageService.getJournal({ userId: id, take: 50 }).pipe(catchError(() => of([] as Adjustment[]))) : of([] as Adjustment[]);
      })
    ),
    { initialValue: [] as Adjustment[] }
  );

  readonly state = toSignal(
    combineLatest([this.route.paramMap, toObservable(this.refresh)]).pipe(
      switchMap(([params]) => {
        const id = params.get('id');
        if (!id) return of({ kind: 'error' as const, message: 'Ce client est introuvable.' });
        return this.adminService.getClient(id).pipe(
          map(data => ({ kind: 'ready' as const, data })),
          catchError((error: HttpErrorResponse) => of({
            kind: 'error' as const,
            message: error.status === 404 ? 'Ce client est introuvable.' : 'Impossible de charger la fiche du client.'
          })),
          startWith({ kind: 'loading' as const })
        );
      })
    ),
    { initialValue: { kind: 'loading' as const } }
  );

  day(iso: string): string {
    return dayFormatter.format(new Date(iso));
  }

  statusLabel(subscription: ClientSubscription): string {
    if (new Date(subscription.expiresAtUtc).getTime() < Date.now()) return 'Expiré';
    if (subscription.creditsRemaining <= 0) return 'Sans crédit';
    return 'Valable';
  }

  extend(subscription: ClientSubscription): void {
    const dialogRef = this.dialog.open<
      ExtendSubscriptionDialogComponent, ExtendSubscriptionDialogData, ExtendSubscriptionDialogResult
    >(ExtendSubscriptionDialogComponent, {
      width: '460px',
      data: { planName: subscription.planName, expiresAtUtc: subscription.expiresAtUtc }
    });

    dialogRef.afterClosed().subscribe(result => {
      if (!result) return;
      this.busy.set(true);
      this.adminService.extendSubscription(subscription.id, result.days, result.reason, result.comment).subscribe({
        next: response => {
          this.busy.set(false);
          this.snackBar.open(
            `Abonnement prolongé jusqu'au ${this.day(response.expiresAtUtc)}.`, 'OK', { duration: 5000 });
          this.refresh.update(value => value + 1);
        },
        error: (error: HttpErrorResponse) => {
          this.busy.set(false);
          this.snackBar.open(
            error.status === 404 ? 'Cet abonnement est introuvable.' : "Impossible de prolonger l'abonnement.",
            'OK', { duration: 6000 });
        }
      });
    });
  }

  adjust(subscription: ClientSubscription, clientName: string): void {
    const dialogRef = this.dialog.open<
      AdjustCreditsDialogComponent, AdjustCreditsDialogData, AdjustCreditsDialogResult
    >(AdjustCreditsDialogComponent, {
      width: '480px',
      data: {
        clientName,
        planName: `${subscription.activityName ?? ''} · ${subscription.planName}`,
        creditsRemaining: subscription.creditsRemaining,
        creditsTotal: subscription.creditsGranted
      }
    });

    dialogRef.afterClosed().subscribe(result => {
      if (!result) return;
      this.busy.set(true);
      this.manageService.adjustCredits(subscription.id, result.delta, result.reason, result.comment).subscribe({
        next: row => {
          this.busy.set(false);
          this.snackBar.open(`Séances mises à jour : ${row.creditsRemaining} restante(s).`, 'OK', { duration: 5000 });
          this.refresh.update(value => value + 1);
        },
        error: (error: HttpErrorResponse) => {
          this.busy.set(false);
          this.snackBar.open(error.error?.message ?? "Impossible d'ajuster les séances.", 'OK', { duration: 6000 });
        }
      });
    });
  }
}
