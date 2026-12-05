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
  private readonly route = inject(ActivatedRoute);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly refresh = signal(0);

  readonly busy = signal(false);
  readonly sessionDate = sessionDate;
  readonly subscriptionColumns = ['plan', 'activity', 'period', 'credits', 'status', 'actions'];
  readonly reservationColumns = ['date', 'activity', 'link'];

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
      this.adminService.extendSubscription(subscription.id, result.days).subscribe({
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
}