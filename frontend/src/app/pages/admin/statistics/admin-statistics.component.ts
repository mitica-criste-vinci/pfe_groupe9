import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { BarListComponent, BarListItem } from '../../../components/charts/bar-list.component';
import { CHART_COLORS, ChartPoint, ChartSeries, WEEKDAY_NAMES } from '../../../components/charts/chart.models';
import { ColumnChartComponent } from '../../../components/charts/column-chart.component';
import { LineChartComponent } from '../../../components/charts/line-chart.component';
import { ClientStatisticsComponent } from './client-statistics.component';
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
const euroRound = new Intl.NumberFormat('fr-BE', { style: 'currency', currency: 'EUR', maximumFractionDigits: 0 });
const shortDay = new Intl.DateTimeFormat('fr-BE', { timeZone: 'UTC', day: 'numeric', month: 'short' });
const shortMonth = new Intl.DateTimeFormat('fr-BE', { timeZone: 'UTC', month: 'short', year: '2-digit' });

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
    BarListComponent,
    ClientStatisticsComponent,
    ColumnChartComponent,
    LineChartComponent,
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

  // ───── Onglets : vue d'ensemble, ou un client (?client=<id>, ouvert depuis sa fiche) ─────
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  readonly clientId = signal<string | null>(this.route.snapshot.queryParamMap.get('client'));
  readonly view = signal<'overview' | 'client'>(this.clientId() ? 'client' : 'overview');

  setView(view: 'overview' | 'client'): void {
    this.view.set(view);
    if (view === 'overview') this.selectClient(null);
  }

  selectClient(userId: string | null): void {
    this.clientId.set(userId);
    if (userId) this.view.set('client');
    void this.router.navigate([], { queryParams: { client: userId }, replaceUrl: true });
  }

  // ───── Graphiques ─────
  /** Euros sans décimales pour les montants ronds (axe), avec centimes sinon. */
  readonly formatEuros = (cents: number) => cents % 100 === 0 ? euroRound.format(cents / 100) : euro.format(cents / 100);
  readonly trendSeries: ChartSeries[] = [
    { key: 'reserved', label: 'Places réservées', color: CHART_COLORS.blue },
    { key: 'present', label: 'Présents', color: CHART_COLORS.aqua },
    { key: 'absent', label: 'Absents', color: CHART_COLORS.orange }
  ];
  readonly revenueSeries: ChartSeries[] = [{ key: 'amount', label: 'Encaissé', color: CHART_COLORS.blue }];

  readonly trendPoints = computed<ChartPoint[]>(() => {
    const report = this.statistics();
    if (!report) return [];
    const weekly = report.trendGranularity === 'week';
    return report.attendanceTrend.map(point => {
      const date = new Date(`${point.periodStart}T12:00:00Z`);
      return {
        label: weekly ? shortDay.format(date) : shortMonth.format(date),
        title: weekly ? `Semaine du ${displayDate.format(date)}` : displayMonth.format(date),
        values: { reserved: point.reservedPlaces, present: point.presentPlaces, absent: point.absentPlaces }
      };
    });
  });

  readonly revenuePoints = computed<ChartPoint[]>(() => (this.statistics()?.monthlyRevenue ?? []).map(month => {
    const date = new Date(Date.UTC(month.year, month.month - 1, 1));
    return {
      label: shortMonth.format(date),
      title: `${this.formatMonth(month.year, month.month)} · ${month.paymentCount} paiement${month.paymentCount > 1 ? 's' : ''}`,
      values: { amount: month.amountCents }
    };
  }));

  readonly attendance = computed(() => {
    const summary = this.statistics()?.summary;
    const present = summary?.presentPlaces ?? 0;
    const absent = summary?.absentPlaces ?? 0;
    const unmarked = summary?.unmarkedPlaces ?? 0;
    return {
      present, absent, unmarked,
      total: present + absent + unmarked,
      presentRate: present + absent === 0 ? 0 : present / (present + absent) * 100,
      parts: [
        { label: 'Présents', value: present, color: CHART_COLORS.aqua },
        { label: 'Absents', value: absent, color: CHART_COLORS.orange },
        { label: 'Non encodés', value: unmarked, color: CHART_COLORS.neutral }
      ]
    };
  });

  readonly weekdayItems = computed<BarListItem[]>(() => (this.statistics()?.weekdays ?? []).map(day => ({
    label: WEEKDAY_NAMES[day.dayOfWeek],
    hint: `${day.sessionCount} séance${day.sessionCount > 1 ? 's' : ''}`,
    value: day.occupancyRate,
    display: `${this.formatPercent(day.occupancyRate)} · ${day.reservedPlaces}/${day.capacity}`
  })));

  readonly activityItems = computed<BarListItem[]>(() => (this.statistics()?.activities ?? []).map(activity => ({
    label: activity.activityName,
    hint: `${activity.sessionCount} séance${activity.sessionCount > 1 ? 's' : ''}`
      + (activity.cancelledSessionCount ? ` · ${activity.cancelledSessionCount} annulée(s)` : ''),
    value: activity.occupancyRate,
    display: `${this.formatPercent(activity.occupancyRate)} · ${activity.reservedPlaces}/${activity.capacity}`
  })));

  readonly paymentItems = computed<BarListItem[]>(() => (this.statistics()?.paymentMethods ?? []).map(method => ({
    label: this.paymentMethodLabel(method.method),
    hint: `${method.paymentCount} paiement${method.paymentCount > 1 ? 's' : ''}`,
    value: method.amountCents,
    display: this.formatCurrency(method.amountCents)
  })));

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
