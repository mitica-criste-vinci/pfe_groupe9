import { Component, computed, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { AdjustmentReason } from '../../../models/manage.models';
import { adjustmentReasonLabels, manualReasons } from '../../../utils/billing-format';

export interface AdjustCreditsDialogData {
  clientName?: string;
  planName: string;
  creditsRemaining: number;
  creditsTotal: number;
}

export interface AdjustCreditsDialogResult {
  delta: number;
  reason: AdjustmentReason;
  comment: string | null;
}

@Component({
  selector: 'app-adjust-credits-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './adjust-credits-dialog.component.html',
  styleUrl: './adjust-credits-dialog.component.css'
})
export class AdjustCreditsDialogComponent {
  readonly data = inject<AdjustCreditsDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<AdjustCreditsDialogComponent, AdjustCreditsDialogResult>>(MatDialogRef);

  readonly reasons = manualReasons;
  readonly reasonLabels = adjustmentReasonLabels;
  readonly mode = signal<'add' | 'remove'>('add');
  readonly amount = signal(1);
  readonly reason = signal<AdjustmentReason>('KinelineCancellation');
  readonly comment = signal('');

  readonly delta = computed(() => (this.mode() === 'add' ? 1 : -1) * this.amount());
  readonly after = computed(() => this.data.creditsRemaining + this.delta());
  readonly invalid = computed(() =>
    this.amount() < 1 || this.amount() > 100 || this.after() < 0 || (this.reason() === 'Other' && !this.comment().trim()));

  step(by: number): void {
    this.amount.update(value => Math.min(100, Math.max(1, value + by)));
  }

  onComment(event: Event): void {
    this.comment.set((event.target as HTMLTextAreaElement).value);
  }

  confirm(): void {
    if (this.invalid()) return;
    this.dialogRef.close({ delta: this.delta(), reason: this.reason(), comment: this.comment().trim() || null });
  }
}
