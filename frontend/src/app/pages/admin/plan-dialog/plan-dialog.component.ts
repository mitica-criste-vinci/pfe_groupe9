import { Component, computed, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { PlanAdmin, PlanRequest } from '../../../models/manage.models';
import { money, validityLabel } from '../../../utils/billing-format';

export interface PlanDialogData {
  /** Formule d'une seule activité. */
  activityId?: number;
  activityName?: string;
  plan?: PlanAdmin;
  /** Formule combinée : les activités proposées et, si le combiné existe déjà, la paire choisie. */
  combo?: { activities: { id: number; name: string }[]; primaryId: number | null; secondaryId: number | null };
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
  readonly isCombo = !!this.data.combo;
  /** Paire modifiable seulement à la création d'un nouveau combiné. */
  readonly pairEditable = this.isCombo && !this.data.plan && this.data.combo!.primaryId === null;
  /** Une formule déjà vendue garde ses séances et sa durée (règle du serveur). */
  readonly locked = (this.data.plan?.soldCount ?? 0) > 0;

  readonly name = signal(this.data.plan?.name ?? '');
  readonly credits = signal(this.data.plan?.creditsGranted ?? 10);
  readonly weeks = signal(this.data.plan ? Math.round(this.data.plan.validityDays / 7 * 10) / 10 : 12);
  readonly price = signal(this.data.plan ? this.data.plan.priceCents / 100 : 100);
  readonly isActive = signal(this.data.plan?.isActive ?? true);
  /** Mise en vente à partir de cette date (AAAA-MM-JJ) ; vide : tout de suite. */
  readonly availableFrom = signal(this.data.plan?.availableFrom ?? '');
  readonly today = new Date().toLocaleDateString('sv-SE', { timeZone: 'Europe/Brussels' });
  /** Formule combinée : les deux activités (séances partagées moitié-moitié). */
  readonly primaryActivityId = signal<number | null>(this.data.plan?.activityId ?? this.data.combo?.primaryId ?? this.data.activityId ?? null);
  readonly secondaryActivityId = signal<number | null>(this.data.plan?.secondaryActivityId ?? this.data.combo?.secondaryId ?? null);
  readonly primaryName = computed(() => this.nameOf(this.primaryActivityId()) || (this.data.activityName ?? ''));
  readonly secondaryName = computed(() => this.nameOf(this.secondaryActivityId()));
  readonly title = computed(() => this.isCombo
    ? (this.pairEditable ? 'Nouveau combiné' : `${this.editing ? 'Modifier la formule' : 'Nouvelle formule'} · Combiné ${this.primaryName()} + ${this.secondaryName()}`)
    : `${this.editing ? 'Modifier la formule' : 'Nouvelle formule'} · ${this.data.activityName}`);
  /** Un combiné réunit deux activités différentes. */
  readonly pairMissing = computed(() => this.isCombo
    && (this.primaryActivityId() === null || this.secondaryActivityId() === null || this.primaryActivityId() === this.secondaryActivityId()));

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
    || this.oddCombo() || this.pairMissing());

  private nameOf(id: number | null): string {
    return this.data.combo?.activities.find(activity => activity.id === id)?.name ?? '';
  }

  idFrom(event: Event): number | null {
    const value = (event.target as HTMLSelectElement).value;
    return value ? Number(value) : null;
  }

  num(event: Event): number { return Number((event.target as HTMLInputElement).value); }
  text(event: Event): string { return (event.target as HTMLInputElement).value; }

  useSuggestedName(): void { this.name.set(this.suggestedName()); }

  save(): void {
    if (this.invalid()) return;
    this.dialogRef.close({
      activityId: this.primaryActivityId()!,
      secondaryActivityId: this.isCombo ? this.secondaryActivityId() : null,
      name: this.name().trim(),
      creditsGranted: this.credits(),
      validityDays: this.validityDays(),
      priceCents: Math.round(this.price() * 100),
      isActive: this.isActive(),
      availableFrom: this.availableFrom() > this.today ? this.availableFrom() : null
    });
  }
}
