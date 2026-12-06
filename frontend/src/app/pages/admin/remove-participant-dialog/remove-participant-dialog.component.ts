import { Component, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';

export interface RemoveParticipantDialogData {
  participantName: string;
  sessionLabel: string;
  usesSubscription: boolean;
}

export interface RemoveParticipantDialogResult {
  restoreCredit: boolean;
}

@Component({
  selector: 'app-remove-participant-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule, MatCheckboxModule],
  templateUrl: './remove-participant-dialog.component.html'
})
export class RemoveParticipantDialogComponent {
  readonly data = inject<RemoveParticipantDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef =
    inject<MatDialogRef<RemoveParticipantDialogComponent, RemoveParticipantDialogResult>>(MatDialogRef);
  readonly restoreCredit = signal(true);

  confirm(): void {
    this.dialogRef.close({ restoreCredit: this.data.usesSubscription && this.restoreCredit() });
  }
}