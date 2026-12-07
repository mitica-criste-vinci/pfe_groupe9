import { Component, inject } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';

export interface ApproveExtensionRequestDialogData {
  clientName: string;
  activityName: string;
  startsOn: string;
  endsOn: string;
  daysRequested: number;
  currentExpiresAt: string;
}

@Component({
  selector: 'app-approve-extension-request-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule],
  templateUrl: './approve-extension-request-dialog.component.html',
  styleUrl: './approve-extension-request-dialog.component.css'
})
export class ApproveExtensionRequestDialogComponent {
  readonly data = inject<ApproveExtensionRequestDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef =
    inject<MatDialogRef<ApproveExtensionRequestDialogComponent, boolean>>(MatDialogRef);

  confirm(): void {
    this.dialogRef.close(true);
  }
}
