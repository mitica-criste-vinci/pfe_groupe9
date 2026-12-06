import { Component, computed, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { adjustmentReasonLabels, manualReasons } from '../../../utils/billing-format';

export interface ExtendSubscriptionDialogData {
  planName: string;
  expiresAtUtc: string;
}

export interface ExtendSubscriptionDialogResult {
  days: number;
  reason: string;
  comment: string | null;
}

const dateFormatter = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels',
  dateStyle: 'long'
});
const dayInMs = 24 * 60 * 60 * 1000;

@Component({
  selector: 'app-extend-subscription-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './extend-subscription-dialog.component.html',
  styleUrl: './extend-subscription-dialog.component.css'
})
export class ExtendSubscriptionDialogComponent {
  readonly data = inject<ExtendSubscriptionDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef =
    inject<MatDialogRef<ExtendSubscriptionDialogComponent, ExtendSubscriptionDialogResult>>(MatDialogRef);

  readonly daysInput = signal('14');
  readonly reason = signal<string>('MedicalCertificate');
  readonly comment = signal('');
  readonly reasons = manualReasons;
  readonly reasonLabels = adjustmentReasonLabels;
  readonly presets = [7, 14, 28];
  readonly commentMissing = computed(() => this.reason() === 'Other' && !this.comment().trim());
  readonly currentDate = dateFormatter.format(new Date(this.data.expiresAtUtc));

  readonly days = computed(() => {
    const value = Number(this.daysInput().trim());
    return Number.isInteger(value) && value >= 1 && value <= 365 ? value : 0;
  });

  private readonly newDate = computed(() => {
    const days = this.days();
    return days ? new Date(new Date(this.data.expiresAtUtc).getTime() + days * dayInMs) : null;
  });

  readonly newDateLabel = computed(() => {
    const date = this.newDate();
    return date ? dateFormatter.format(date) : null;
  });

  readonly stillExpired = computed(() => {
    const date = this.newDate();
    return date !== null && date.getTime() < Date.now();
  });

  onComment(event: Event): void {
    this.comment.set((event.target as HTMLTextAreaElement).value);
  }

  onDays(event: Event): void {
    this.daysInput.set((event.target as HTMLInputElement).value);
  }

  confirm(): void {
    const days = this.days();
    if (days && !this.commentMissing()) this.dialogRef.close({ days, reason: this.reason(), comment: this.comment().trim() || null });
  }
}