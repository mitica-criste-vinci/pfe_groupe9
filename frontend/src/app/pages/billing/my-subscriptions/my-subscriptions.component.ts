import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { activityPages } from '../../../config/activities';
import { ClientBillingOverview } from '../../../models/billing.models';
import { BillingService } from '../../../services/billing.service';
import {
  activitySlug, apiError, daysLeft, formatDate, formatDateTime, methodLabels, money, statusLabels
} from '../../../utils/billing-format';

@Component({
  selector: 'app-my-subscriptions',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './my-subscriptions.component.html',
  styleUrl: './my-subscriptions.component.css'
})
export class MySubscriptionsComponent {
  private readonly billing = inject(BillingService);

  readonly overview = signal<ClientBillingOverview | null>(null);
  readonly error = signal('');
  readonly activityPages = activityPages;

  readonly money = money;
  readonly formatDate = formatDate;
  readonly formatDateTime = formatDateTime;
  readonly daysLeft = daysLeft;
  readonly methodLabels = methodLabels;
  readonly statusLabels = statusLabels;
  readonly activitySlug = activitySlug;

  readonly active = computed(() => this.overview()?.subscriptions.filter(s => s.state === 'Active') ?? []);
  readonly past = computed(() => this.overview()?.subscriptions.filter(s => s.state !== 'Active') ?? []);
  readonly payments = computed(() => this.overview()?.payments.filter(p => p.status !== 'Pending') ?? []);
  readonly activeIds = computed(() => new Set(this.active().map(s => s.activityId)));

  constructor() {
    this.billing.getMine().subscribe({
      next: overview => this.overview.set(overview),
      error: error => this.error.set(apiError(error))
    });
  }

  dots(total: number, remaining: number): boolean[] {
    // Au-delà de 20 séances, une barre est plus lisible que des pastilles.
    return total <= 20 ? Array.from({ length: total }, (_, i) => i < remaining) : [];
  }

  percent(total: number, remaining: number): number {
    return total > 0 ? Math.round((remaining / total) * 100) : 0;
  }
}
