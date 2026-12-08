import { Component, inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';

export interface CancelReservationDialogData {
  activityName: string;
  sessionLabel: string;
  usesSubscription: boolean;
  partySize: number;
  /** Date limite dépassée : la séance sera décomptée de l’abonnement. */
  late: boolean;
  deadlineLabel: string;
}

@Component({
  selector: 'app-cancel-reservation-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule],
  templateUrl: './cancel-reservation-dialog.component.html'
})
export class CancelReservationDialogComponent {
  readonly data = inject<CancelReservationDialogData>(MAT_DIALOG_DATA);
}