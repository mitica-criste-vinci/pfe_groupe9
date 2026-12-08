import { Component, inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';

export interface CancelClientReservationDialogData {
  participantName: string;
  sessionLabel: string;
  usesSubscription: boolean;
  partySize: number;
}

@Component({
  selector: 'app-cancel-client-reservation-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule],
  templateUrl: './cancel-client-reservation-dialog.component.html'
})
export class CancelClientReservationDialogComponent {
  readonly data = inject<CancelClientReservationDialogData>(MAT_DIALOG_DATA);
}
