import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ClosurePeriod } from '../../../models/closure-period.models';
import { AdminService } from '../../../services/admin.service';
import { apiError } from '../../../utils/billing-format';

const brusselsDate = new Intl.DateTimeFormat('sv-SE', {
  timeZone: 'Europe/Brussels', year: 'numeric', month: '2-digit', day: '2-digit'
});
const brusselsDateLabel = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels', dateStyle: 'medium'
});

@Component({
  selector: 'app-closure-periods',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink, MatButtonModule, MatFormFieldModule, MatInputModule],
  templateUrl: './closure-periods.component.html',
  styleUrl: './closure-periods.component.css'
})
export class ClosurePeriodsComponent {
  private readonly formBuilder = inject(FormBuilder).nonNullable;
  private readonly admin = inject(AdminService);
  private readonly snack = inject(MatSnackBar);

  readonly saving = signal(false);
  readonly error = signal('');
  readonly periods = signal<ClosurePeriod[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal('');
  readonly today = brusselsDate.format(new Date());
  readonly holidayYear = signal(Number(this.today.slice(0, 4)));
  readonly form = this.formBuilder.group({
    startsOn: ['', Validators.required],
    endsOn: ['', Validators.required],
    reason: ['', [
      Validators.required, Validators.pattern(/\S/), Validators.minLength(3), Validators.maxLength(200)
    ]]
  });

  constructor() {
    this.load();
  }

  get dateRangeInvalid(): boolean {
    const { startsOn, endsOn } = this.form.getRawValue();
    return Boolean(startsOn && endsOn && endsOn < startsOn);
  }

  get startDateInPast(): boolean {
    const startsOn = this.form.controls.startsOn.value;
    return Boolean(startsOn && startsOn < this.today);
  }

  get endDateInPast(): boolean {
    const endsOn = this.form.controls.endsOn.value;
    return Boolean(endsOn && endsOn < this.today);
  }

  load(year = this.holidayYear()): void {
    this.loading.set(true);
    this.loadError.set('');
    this.admin.getClosurePeriods(year).subscribe({
      next: periods => {
        this.periods.set(periods);
        this.loading.set(false);
      },
      error: error => {
        this.loadError.set(apiError(error, 'Impossible de charger les périodes de fermeture.'));
        this.loading.set(false);
      }
    });
  }

  changeHolidayYear(event: Event): void {
    const year = Number((event.target as HTMLInputElement).value);
    if (!Number.isInteger(year) || year < 1900 || year > 9998) return;
    this.holidayYear.set(year);
    this.load(year);
  }

  formatPeriod(period: ClosurePeriod): string {
    const start = brusselsDateLabel.format(new Date(period.startsAtUtc));
    const endExclusive = new Date(period.endsAtUtc);
    endExclusive.setTime(endExclusive.getTime() - 1);
    const end = brusselsDateLabel.format(endExclusive);
    return start === end ? start : `${start} – ${end}`;
  }

  isPast(period: ClosurePeriod): boolean {
    return new Date(period.endsAtUtc).getTime() <= Date.now();
  }

  submit(): void {
    this.error.set('');
    this.form.markAllAsTouched();
    if (this.form.invalid || this.dateRangeInvalid || this.startDateInPast
        || this.endDateInPast || this.saving()) return;

    const { startsOn, endsOn, reason } = this.form.getRawValue();
    this.saving.set(true);
    this.admin.createClosurePeriod({
      startsOn,
      endsOn,
      reason: reason.trim()
    }).subscribe({
      next: response => {
        this.saving.set(false);
        this.form.reset({ startsOn: '', endsOn: '', reason: '' });
        const count = response.cancelledSessionCount;
        const message = count === 0
          ? 'Période ajoutée. Aucune séance existante à annuler.'
          : `${count} séance${count > 1 ? 's' : ''} annulée${count > 1 ? 's' : ''} avec la période de fermeture.`;
        this.snack.open(message, 'OK', { duration: 6000 });
        this.load();
      },
      error: error => {
        this.saving.set(false);
        this.error.set(apiError(error, 'Impossible d’ajouter cette période.'));
      }
    });
  }
}
