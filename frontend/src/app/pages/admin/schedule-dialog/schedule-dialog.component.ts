import { Component, computed, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { ScheduleAdmin, ScheduleRequest, weekDays } from '../../../models/manage.models';

export interface ScheduleDialogData {
  activityId: number;
  activityName: string;
  schedule?: ScheduleAdmin;
}

/** Ajout ou modification d'un créneau hebdomadaire (les séances suivent automatiquement). */
@Component({
  selector: 'app-schedule-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule],
  templateUrl: './schedule-dialog.component.html',
  styleUrl: './schedule-dialog.component.css'
})
export class ScheduleDialogComponent {
  readonly data = inject<ScheduleDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<ScheduleDialogComponent, ScheduleRequest>>(MatDialogRef);

  readonly editing = !!this.data.schedule;
  readonly weekDays = weekDays;
  readonly day = signal(this.data.schedule?.dayOfWeek ?? 1);
  readonly time = signal(this.data.schedule?.startTime ?? '18:30');
  readonly duration = signal(this.data.schedule?.durationMinutes ?? 45);
  readonly capacity = signal(this.data.schedule?.capacity ?? 16);
  readonly coach = signal(this.data.schedule?.coachName ?? '');

  readonly invalid = computed(() => !/^([01]\d|2[0-3]):[0-5]\d$/.test(this.time())
    || this.duration() < 15 || this.duration() > 240 || this.capacity() < 1 || this.capacity() > 100);

  num(event: Event): number { return Number((event.target as HTMLInputElement).value); }
  text(event: Event): string { return (event.target as HTMLInputElement).value; }

  save(): void {
    if (this.invalid()) return;
    this.dialogRef.close({
      activityId: this.data.activityId,
      dayOfWeek: this.day(),
      startTime: this.time(),
      durationMinutes: this.duration(),
      capacity: this.capacity(),
      coachName: this.coach().trim() || null
    });
  }
}
