import { Component, computed, inject, signal } from '@angular/core';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { CreateActivityRequest, weekDays } from '../../../models/manage.models';
import { money } from '../../../utils/billing-format';

interface PlanDraft { credits: number; weeks: number; price: number; }
interface SlotDraft { day: number; time: string; duration: number; capacity: number; coach: string; }

/**
 * Création d'une activité en une seule fois : présentation, au moins une formule et au moins
 * un créneau hebdomadaire (sans eux, les clients ne pourraient ni l'acheter ni la réserver).
 */
@Component({
  selector: 'app-activity-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule],
  templateUrl: './activity-dialog.component.html',
  styleUrl: './activity-dialog.component.css'
})
export class ActivityDialogComponent {
  private readonly dialogRef = inject<MatDialogRef<ActivityDialogComponent, CreateActivityRequest>>(MatDialogRef);

  readonly weekDays = weekDays;
  readonly name = signal('');
  readonly summary = signal('');
  readonly description = signal('');
  /** Lancement (AAAA-MM-JJ) ; vide : disponible tout de suite. */
  readonly startsOn = signal('');
  readonly today = new Date().toLocaleDateString('sv-SE', { timeZone: 'Europe/Brussels' });
  readonly plans = signal<PlanDraft[]>([{ credits: 10, weeks: 12, price: 150 }]);
  readonly slots = signal<SlotDraft[]>([{ day: 2, time: '18:30', duration: 50, capacity: 8, coach: '' }]);

  readonly planErrors = computed(() => this.plans().map(plan =>
    plan.credits < 1 || plan.credits > 200 || plan.weeks < 0.5 || plan.weeks > 104 || plan.price < 1 || plan.price > 10000));
  readonly slotErrors = computed(() => this.slots().map(slot =>
    !/^([01]\d|2[0-3]):[0-5]\d$/.test(slot.time) || slot.duration < 15 || slot.duration > 240
    || slot.capacity < 1 || slot.capacity > 100));
  readonly duplicateSlot = computed(() => {
    const keys = this.slots().map(slot => `${slot.day}-${slot.time}`);
    return new Set(keys).size !== keys.length;
  });
  readonly invalid = computed(() =>
    this.name().trim().length < 2 || this.summary().trim().length < 2
    || this.plans().length === 0 || this.slots().length === 0
    || this.planErrors().some(Boolean) || this.slotErrors().some(Boolean) || this.duplicateSlot());

  planName(plan: PlanDraft): string {
    if (plan.credits === 1) return '1 séance';
    const days = Math.round(plan.weeks * 7);
    const validity = days % 365 === 0 ? `${days / 365} an` : days % 7 === 0 ? `${days / 7} semaines` : `${days} jours`;
    return `${plan.credits} séances · ${validity}`;
  }

  perSession(plan: PlanDraft): string {
    return plan.credits > 0 ? money(Math.round(plan.price * 100 / plan.credits)) : '—';
  }

  addPlan(): void { this.plans.update(list => [...list, { credits: 20, weeks: 25, price: 280 }]); }
  removePlan(index: number): void { this.plans.update(list => list.filter((_, i) => i !== index)); }
  setPlan(index: number, patch: Partial<PlanDraft>): void {
    this.plans.update(list => list.map((plan, i) => i === index ? { ...plan, ...patch } : plan));
  }

  addSlot(): void {
    const last = this.slots().at(-1);
    this.slots.update(list => [...list, { day: 4, time: last?.time ?? '18:30', duration: last?.duration ?? 50, capacity: last?.capacity ?? 8, coach: '' }]);
  }
  removeSlot(index: number): void { this.slots.update(list => list.filter((_, i) => i !== index)); }
  setSlot(index: number, patch: Partial<SlotDraft>): void {
    this.slots.update(list => list.map((slot, i) => i === index ? { ...slot, ...patch } : slot));
  }

  num(event: Event): number { return Number((event.target as HTMLInputElement).value); }
  text(event: Event): string { return (event.target as HTMLInputElement).value; }

  save(): void {
    if (this.invalid()) return;
    this.dialogRef.close({
      name: this.name().trim(),
      summary: this.summary().trim(),
      description: this.description().trim(),
      startsOn: this.startsOn() > this.today ? this.startsOn() : null,
      plans: this.plans().map(plan => ({
        name: this.planName(plan),
        creditsGranted: plan.credits,
        validityDays: Math.round(plan.weeks * 7),
        priceCents: Math.round(plan.price * 100)
      })),
      schedules: this.slots().map(slot => ({
        activityId: 0,
        dayOfWeek: slot.day,
        startTime: slot.time,
        durationMinutes: slot.duration,
        capacity: slot.capacity,
        coachName: slot.coach.trim() || null
      }))
    });
  }
}
