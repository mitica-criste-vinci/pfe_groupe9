import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { AdminStatistics } from '../../../models/admin-statistics.models';
import { AdminStatisticsService } from '../../../services/admin-statistics.service';
import { apiError } from '../../../utils/billing-format';

const brusselsDate = new Intl.DateTimeFormat('sv-SE', {
  timeZone: 'Europe/Brussels', year: 'numeric', month: '2-digit', day: '2-digit'
});
const displayDate = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels', dateStyle: 'medium'
});
const displayMonth = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'UTC', month: 'long', year: 'numeric'
});
const euro = new Intl.NumberFormat('fr-BE', { style: 'currency', currency: 'EUR' });

type RangePreset = 'last30' | 'last90' | 'last365' | 'month' | 'year' | 'custom';

function offsetDate(date: string, days: number): string {
  const result = new Date(`${date}T00:00:00Z`);
  result.setUTCDate(result.getUTCDate() + days);
  return result.toISOString().slice(0, 10);
}

function firstDayOfMonth(date: string): string {
  return `${date.slice(0, 7)}-01`;
}

function firstDayOfYear(date: string): string {
  return `${date.slice(0, 4)}-01-01`;
}

@Component({
  selector: 'app-admin-statistics',
  standalone: true,
  imports: [
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule
  ],
  templateUrl: './admin-statistics.component.html',
  styleUrl: './admin-statistics.component.css'
})
export class AdminStatisticsComponent {
  private readonly statisticsService = inject(AdminStatisticsService);
  readonly today = brusselsDate.format(new Date());
  readonly preset = signal<RangePreset>('last30');
  readonly fromDate = signal(offsetDate(this.today, -29));
  readonly toDate = signal(this.today);
  readonly selectedActivityId = signal<number | null>(null);
  readonly statistics = signal<AdminStatistics | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly rangeValid = computed(() =>
    Boolean(this.fromDate() && this.toDate() && this.fromDate() <= this.toDate()));

  constructor() {
    this.load();
  }

  changePreset(value: RangePreset): void {
    this.preset.set(value);
    if (value === 'custom') return;

    this.toDate.set(this.today);
    switch (value) {
      case 'last30':
        this.fromDate.set(offsetDate(this.today, -29));
        break;
      case 'last90':
        this.fromDate.set(offsetDate(this.today, -89));
        break;
      case 'last365':
        this.fromDate.set(offsetDate(this.today, -364));
        break;
      case 'month':
        this.fromDate.set(firstDayOfMonth(this.today));
        break;
      case 'year':
        this.fromDate.set(firstDayOfYear(this.today));
        break;
    }
    this.load();
  }

  changeDate(field: 'from' | 'to', event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.preset.set('custom');
    if (field === 'from') this.fromDate.set(value);
    else this.toDate.set(value);
  }

  changeActivity(value: number | null): void {
    this.selectedActivityId.set(value);
    this.load();
  }

  load(): void {
    this.error.set('');
    if (!this.rangeValid()) {
      this.error.set('La date de début doit être antérieure ou égale à la date de fin.');
      return;
    }

    this.loading.set(true);
    this.statisticsService.getStatistics(
      this.fromDate(), this.toDate(), this.selectedActivityId()).subscribe({
      next: statistics => {
        this.statistics.set(statistics);
        this.loading.set(false);
      },
      error: error => {
        this.error.set(apiError(error, 'Impossible de charger les statistiques.'));
        this.loading.set(false);
      }
    });
  }

  formatCurrency(amountCents: number): string {
    return euro.format(amountCents / 100);
  }

  formatPercent(value: number): string {
    return `${value.toLocaleString('fr-BE', { maximumFractionDigits: 1 })} %`;
  }

  progressValue(value: number): number {
    return Math.max(0, Math.min(100, value));
  }

  formatMonth(year: number, month: number): string {
    return displayMonth.format(new Date(Date.UTC(year, month - 1, 1)));
  }

  formatDate(value: string): string {
    return displayDate.format(new Date(`${value}T12:00:00Z`));
  }

  paymentMethodLabel(method: string): string {
    switch (method) {
      case 'Online': return 'En ligne';
      case 'QrCode': return 'QR code';
      case 'Cash': return 'Espèces';
      case 'Card': return 'Carte';
      default: return method;
    }
  }
}
