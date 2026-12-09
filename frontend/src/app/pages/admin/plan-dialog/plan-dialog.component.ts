import { Component, computed, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { PlanAdmin, PlanRequest } from '../../../models/manage.models';
import { money, validityLabel } from '../../../utils/billing-format';

export interface PlanDialogData {
  activityId: number;
  activityName: string;
  plan?: PlanAdmin;
  /** Activités avec lesquelles la formule peut être combinée. */
  otherActivities: { id: number; name: string }[];
}

@Component({
  selector: 'app-plan-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatSlideToggleModule],
  templateUrl: './plan-dialog.component.html',
  styleUrl: './plan-dialog.component.css'
})
export class PlanDialogComponent {
  readonly data = inject<PlanDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<PlanDialogComponent, PlanRequest>>(MatDialogRef);

  readonly editing = !!this.data.plan;
  /** Une formule déjà vendue garde ses séances et sa durée (règle du serveur). */
  readonly locked = (this.data.plan?.soldCount ?? 0) > 0;

  readonly name = signal(this.data.plan?.name ?? '');
  readonly credits = signal(this.data.plan?.creditsGranted ?? 10);
  readonly weeks = signal(this.data.plan ? Math.round(this.data.plan.validityDays / 7 * 10) / 10 : 12);
  readonly price = signal(this.data.plan ? this.data.plan.priceCents / 100 : 100);
  readonly isActive = signal(this.data.plan?.isActive ?? true);
  /** Formule combinée : seconde activité (séances partagées moitié-moitié). */
  readonly secondaryActivityId = signal<number | null>(this.data.plan?.secondaryActivityId ?? null);
  readonly secondaryName = computed(() =>
    this.data.otherActivities.find(activity => activity.id === this.secondaryActivityId())?.name ?? '');

  readonly validityDays = computed(() => Math.round(this.weeks() * 7));
  readonly perSession = computed(() => this.credits() > 0 ? money(Math.round(this.price() * 100 / this.credits())) : '—');
  readonly suggestedName = computed(() => this.secondaryActivityId()
    ? `Combiné ${this.credits() / 2} + ${this.credits() / 2} · ${validityLabel(this.validityDays())}`
    : this.credits() === 1 ? '1 séance' : `${this.credits()} séances · ${validityLabel(this.validityDays())}`);
  /** Un combiné partage ses séances moitié-moitié : nombre pair obligatoire. */
  readonly oddCombo = computed(() => this.secondaryActivityId() !== null && this.credits() % 2 !== 0);
  readonly invalid = computed(() =>
    this.name().trim().length < 2 || this.credits() < 1 || this.credits() > 200
    || this.validityDays() < 1 || this.validityDays() > 730 || this.price() < 1 || this.price() > 10000
    || this.oddCombo());

  secondaryFrom(event: Event): number | null {
    const value = (event.target as HTMLSelectElement).value;
    return value ? Number(value) : null;
  }

  num(event: Event): number { return Number((event.target as HTMLInputElement).value); }
  text(event: Event): string { return (event.target as HTMLInputElement).value; }

  useSuggestedName(): void { this.name.set(this.suggestedName()); }

  save(): void {
    if (this.invalid()) return;
    this.dialogRef.close({
      activityId: this.data.activityId,
      secondaryActivityId: this.secondaryActivityId(),
      name: this.name().trim(),
      creditsGranted: this.credits(),
      validityDays: this.validityDays(),
      priceCents: Math.round(this.price() * 100),
      isActive: this.isActive()
    });
  }
}
