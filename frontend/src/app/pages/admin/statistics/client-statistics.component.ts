import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { BarListComponent, BarListItem } from '../../../components/charts/bar-list.component';
import { CHART_COLORS, ChartPoint, ChartSeries, WEEKDAY_NAMES } from '../../../components/charts/chart.models';
import { ColumnChartComponent } from '../../../components/charts/column-chart.component';
import { ClientSummary } from '../../../models/admin.models';
import { ClientStatistics } from '../../../models/admin-statistics.models';
import { AdminStatisticsService } from '../../../services/admin-statistics.service';
import { AdminService } from '../../../services/admin.service';
import { apiError } from '../../../utils/billing-format';

const euro = new Intl.NumberFormat('fr-BE', { style: 'currency', currency: 'EUR' });
const day = new Intl.DateTimeFormat('fr-BE', { timeZone: 'Europe/Brussels', dateStyle: 'medium' });
const shortMonth = new Intl.DateTimeFormat('fr-BE', { timeZone: 'UTC', month: 'short' });
const longMonth = new Intl.DateTimeFormat('fr-BE', { timeZone: 'UTC', month: 'long', year: 'numeric' });

interface Insight { tone: 'warn' | 'info' | 'good'; icon: string; text: string; }

/** Suivi d'un client : recherche, assiduité, habitudes et historique des abonnements. */
@Component({
  selector: 'app-client-statistics',
  standalone: true,
  imports: [RouterLink, MatCardModule, MatProgressBarModule, BarListComponent, ColumnChartComponent],
  templateUrl: './client-statistics.component.html',
  styleUrls: ['./admin-statistics.component.css', './client-statistics.component.css']
})
export class ClientStatisticsComponent {
  private readonly admin = inject(AdminService);
  private readonly statisticsService = inject(AdminStatisticsService);

  readonly userId = input<string | null>(null);
  readonly userIdChange = output<string | null>();

  readonly search = signal('');
  readonly results = signal<ClientSummary[]>([]);
  readonly searching = signal(false);
  readonly stats = signal<ClientStatistics | null>(null);
  readonly loading = signal(false);
  readonly error = signal('');
  private searchTimer?: ReturnType<typeof setTimeout>;

  readonly monthSeries: ChartSeries[] = [
    { key: 'present', label: 'Présent', color: CHART_COLORS.aqua },
    { key: 'absent', label: 'Absent', color: CHART_COLORS.orange },
    { key: 'cancelled', label: 'Annulé par le client', color: CHART_COLORS.blue },
    { key: 'unmarked', label: 'Non encodé', color: CHART_COLORS.neutral }
  ];

  constructor() {
    effect(() => {
      const id = this.userId();
      if (id) this.load(id);
      else this.stats.set(null);
    });
  }

  onSearch(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchTimer);
    if (value.trim().length < 2) { this.results.set([]); return; }
    this.searchTimer = setTimeout(() => {
      this.searching.set(true);
      this.admin.lookupClients(value.trim()).subscribe({
        next: clients => { this.results.set(clients); this.searching.set(false); },
        error: () => { this.results.set([]); this.searching.set(false); }
      });
    }, 250);
  }

  pick(client: ClientSummary): void {
    this.results.set([]);
    this.search.set('');
    this.userIdChange.emit(client.userId);
  }

  clear(): void {
    this.userIdChange.emit(null);
  }

  private load(userId: string): void {
    this.loading.set(true);
    this.error.set('');
    this.statisticsService.getClientStatistics(userId).subscribe({
      next: stats => { this.stats.set(stats); this.loading.set(false); },
      error: error => { this.stats.set(null); this.error.set(apiError(error, 'Impossible de charger ce client.')); this.loading.set(false); }
    });
  }

  readonly monthPoints = computed<ChartPoint[]>(() => (this.stats()?.months ?? []).map(month => {
    const date = new Date(Date.UTC(month.year, month.month - 1, 1));
    return {
      label: shortMonth.format(date),
      title: longMonth.format(date),
      values: { present: month.present, absent: month.absent, cancelled: month.cancelled, unmarked: month.unmarked }
    };
  }));

  readonly weekdayItems = computed<BarListItem[]>(() => {
    const days = this.stats()?.weekdays ?? [];
    const total = days.reduce((sum, item) => sum + item.count, 0);
    return days.map(item => ({
      label: WEEKDAY_NAMES[item.dayOfWeek],
      value: item.count,
      display: `${item.count} · ${this.percent(total ? item.count / total * 100 : 0)}`
    }));
  });

  readonly activityItems = computed<BarListItem[]>(() => (this.stats()?.activities ?? []).map(activity => ({
    label: activity.activityName,
    hint: activity.absent ? `${activity.absent} absence${activity.absent > 1 ? 's' : ''}` : undefined,
    value: activity.present,
    display: `${activity.present} présence${activity.present > 1 ? 's' : ''}`
  })));

  /** Points d'attention calculés à partir des chiffres, pour aider à relancer le bon client. */
  readonly insights = computed<Insight[]>(() => {
    const s = this.stats();
    if (!s) return [];
    const items: Insight[] = [];
    const since = this.daysSince(s.lastAttendedUtc);
    if (since !== null && since > 30 && s.upcomingCount === 0) {
      items.push({ tone: 'warn', icon: 'person_off', text: `Pas venu depuis ${since} jours et aucune séance prévue : un client à relancer.` });
    }
    const marked = s.presentCount + s.absentCount;
    if (marked >= 4 && s.absenceRate >= 25) {
      items.push({ tone: 'warn', icon: 'event_busy', text: `Absent à ${this.percent(s.absenceRate)} des séances réservées : rappelez-lui de se désinscrire à temps.` });
    }
    if (s.creditsLost > 0) {
      items.push({ tone: 'info', icon: 'hourglass_disabled', text: `${s.creditsLost} séance${s.creditsLost > 1 ? 's' : ''} perdue${s.creditsLost > 1 ? 's' : ''} sur des abonnements expirés : une formule plus longue lui conviendrait peut-être.` });
    }
    const active = s.subscriptions.find(sub => sub.state === 'Active');
    if (active && active.creditsRemaining <= 2) {
      items.push({ tone: 'info', icon: 'autorenew', text: `Plus que ${active.creditsRemaining} séance${active.creditsRemaining > 1 ? 's' : ''} sur son abonnement ${active.activityName} : bon moment pour proposer un renouvellement.` });
    }
    if (marked >= 8 && s.attendanceRate >= 90) {
      items.push({ tone: 'good', icon: 'workspace_premium', text: `Client très assidu : ${this.percent(s.attendanceRate)} de présence.` });
    }
    return items;
  });

  daysSince(utc: string | null): number | null {
    return utc ? Math.max(0, Math.floor((Date.now() - new Date(utc).getTime()) / 86_400_000)) : null;
  }

  usage(total: number, remaining: number): number {
    return total > 0 ? Math.max(0, Math.min(100, (total - remaining) / total * 100)) : 0;
  }

  stateLabel(state: string): string {
    return { Active: 'En cours', Upcoming: 'À venir', Exhausted: 'Épuisé', Expired: 'Expiré' }[state] ?? state;
  }

  weekday(index: number | null): string {
    return index === null ? '—' : WEEKDAY_NAMES[index];
  }

  telLink(phone: string): string {
    return phone.replace(/[^\d+]/g, '');
  }

  percent(value: number): string {
    return `${value.toLocaleString('fr-BE', { maximumFractionDigits: 1 })} %`;
  }

  money(cents: number): string {
    return euro.format(cents / 100);
  }

  date(utc: string | null): string {
    return utc ? day.format(new Date(utc)) : '—';
  }
}
