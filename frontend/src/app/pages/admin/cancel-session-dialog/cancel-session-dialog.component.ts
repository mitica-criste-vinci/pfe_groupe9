import { Component, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';

export interface CancelSessionDialogData {
  activityName: string;
  sessionLabel: string;
  participantCount: number;
}

@Component({
  selector: 'app-cancel-session-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule],
  templateUrl: './cancel-session-dialog.component.html',
  styleUrl: './cancel-session-dialog.component.css'
})
export class CancelSessionDialogComponent {
  readonly data = inject<CancelSessionDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<CancelSessionDialogComponent, string>>(MatDialogRef);
  readonly reason = signal('');

  onReason(event: Event): void {
    this.reason.set((event.target as HTMLTextAreaElement).value);
  }

  confirm(): void {
    const reason = this.reason().trim();
    if (reason) this.dialogRef.close(reason);
  }
}
