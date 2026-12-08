import { Component, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';

export interface RejectExtensionRequestDialogData {
  clientName: string;
  activityName: string;
  startsOn: string;
  endsOn: string;
}

@Component({
  selector: 'app-reject-extension-request-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule],
  templateUrl: './reject-extension-request-dialog.component.html',
  styleUrl: './reject-extension-request-dialog.component.css'
})
export class RejectExtensionRequestDialogComponent {
  readonly data = inject<RejectExtensionRequestDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef =
    inject<MatDialogRef<RejectExtensionRequestDialogComponent, string>>(MatDialogRef);
  readonly reason = signal('');

  onReason(event: Event): void {
    this.reason.set((event.target as HTMLTextAreaElement).value);
  }

  confirm(): void {
    const reason = this.reason().trim();
    if (reason) this.dialogRef.close(reason);
  }
}
