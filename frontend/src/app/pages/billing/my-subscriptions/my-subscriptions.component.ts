import { Component, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { activityPages } from '../../../config/activities';
import {
  ClientBillingOverview, ClientExtensionRequest, PurchaseAvailability, Subscription, purchaseForPlan
} from '../../../models/billing.models';
import { BillingService } from '../../../services/billing.service';
import {
  activitySlug, apiError, comboAnchor, daysLeft, formatDate, formatDateTime, methodLabels, money, statusLabels
} from '../../../utils/billing-format';
import {
  RequestExtensionDialogComponent, RequestExtensionDialogData, RequestExtensionDialogResult
} from '../request-extension-dialog/request-extension-dialog.component';

@Component({
  selector: 'app-my-subscriptions',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './my-subscriptions.component.html',
  styleUrl: './my-subscriptions.component.css'
})
export class MySubscriptionsComponent {
  private readonly billing = inject(BillingService);
  private readonly dialog = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);

  readonly overview = signal<ClientBillingOverview | null>(null);
  readonly error = signal('');
  /** Cartes dont les détails sont dépliés (sur téléphone, ils sont repliés par défaut). */
  private readonly openDetails = signal<ReadonlySet<number>>(new Set());
  readonly extensionRequests = signal<ClientExtensionRequest[]>([]);
  readonly extensionRequestsError = signal('');
  readonly requestingSubscriptionId = signal<number | null>(null);
  readonly activityPages = activityPages;

  readonly money = money;
  readonly formatDate = formatDate;
  readonly formatDateTime = formatDateTime;
  readonly daysLeft = daysLeft;
  readonly methodLabels = methodLabels;
  readonly statusLabels = statusLabels;
  readonly activitySlug = activitySlug;
  readonly comboAnchor = comboAnchor;

  // Abonnement en cours d’abord, puis l’abonnement anticipé qui le suivra.
  readonly active = computed(() => (this.overview()?.subscriptions ?? [])
    .filter(s => s.state === 'Active' || s.state === 'Upcoming')
    .sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc)));
  readonly past = computed(() => this.overview()?.subscriptions.filter(s => s.state === 'Exhausted' || s.state === 'Expired') ?? []);
  readonly payments = computed(() => this.overview()?.payments.filter(p => p.status !== 'Pending') ?? []);

  /** Achat d’une formule de cette activité seule. */
  purchaseFor(activityId: number): PurchaseAvailability | null {
    return purchaseForPlan(this.overview()?.purchase, { activityId });
  }

  /** Achats de formules combinées (une entrée par paire d’activités). */
  readonly comboPurchases = computed(() => (this.overview()?.purchase ?? []).filter(item => !!item.secondaryActivityId));

  comboName(item: PurchaseAvailability): string {
    const name = (id: number | null | undefined) => this.activityPages().find(page => page.id === id)?.name ?? '';
    return `${name(item.activityId)} + ${name(item.secondaryActivityId)}`;
  }

  /** Activités d’un abonnement (deux pour un combiné), pour les liens de réservation. */
  activityIdsOf(sub: Subscription): number[] {
    return sub.secondaryActivityId ? [sub.activityId, sub.secondaryActivityId] : [sub.activityId];
  }

  activityName(id: number): string {
    return this.activityPages().find(page => page.id === id)?.name ?? '';
  }

  constructor() {
    this.loadOverview();
    this.loadExtensionRequests();
  }

  loadOverview(): void {
    this.billing.getMine().subscribe({
      next: overview => { this.overview.set(overview); this.error.set(''); },
      error: error => this.error.set(apiError(error))
    });
  }

  loadExtensionRequests(): void {
    this.billing.getExtensionRequests().subscribe({
      next: requests => { this.extensionRequests.set(requests); this.extensionRequestsError.set(''); },
      error: error => this.extensionRequestsError.set(apiError(error))
    });
  }

  extensionRequestFor(subscriptionId: number): ClientExtensionRequest | undefined {
    return this.extensionRequests().find(request => request.subscriptionId === subscriptionId);
  }

  canRequestExtension(subscription: Subscription): boolean {
    return subscription.state === 'Active' || subscription.state === 'Expired';
  }

  extensionStatusLabel(status: ClientExtensionRequest['status']): string {
    switch (status) {
      case 'Pending': return 'En attente de validation';
      case 'Approved': return 'Demande acceptée';
      case 'Rejected': return 'Demande refusée';
    }
  }

  requestExtension(subscription: Subscription): void {
    if (!this.canRequestExtension(subscription)
        || this.extensionRequestFor(subscription.id)?.status === 'Pending'
        || this.requestingSubscriptionId() !== null) return;

    this.dialog.open<
      RequestExtensionDialogComponent, RequestExtensionDialogData, RequestExtensionDialogResult
    >(RequestExtensionDialogComponent, {
      width: '520px',
      data: {
        activityName: subscription.activityName,
        planName: subscription.planName,
        expiresAtUtc: subscription.expiresAtUtc
      }
    }).afterClosed().subscribe(result => {
      if (!result) return;
      const form = new FormData();
      form.append('Category', result.category);
      form.append('StartsOn', result.startsOn);
      form.append('EndsOn', result.endsOn);
      if (result.comment) form.append('Comment', result.comment);
      if (result.certificate) form.append('Certificate', result.certificate, result.certificate.name);

      this.requestingSubscriptionId.set(subscription.id);
      this.billing.requestExtension(subscription.id, form).subscribe({
        next: () => {
          this.requestingSubscriptionId.set(null);
          this.snack.open('Demande envoyée au gestionnaire.', 'OK', { duration: 5000 });
          this.loadExtensionRequests();
        },
        error: (error: HttpErrorResponse) => {
          this.requestingSubscriptionId.set(null);
          const message = (error.error as { message?: string } | null)?.message ?? apiError(error);
          this.snack.open(message, 'OK', { duration: 7000 });
          if (error.status === 409) this.loadExtensionRequests();
        }
      });
    });
  }

  /** Une pastille par séance : faite (vide), réservée, puis libre. */
  dots(sub: { creditsGranted: number; creditsRemaining: number; creditsReserved: number }): Array<'used' | 'reserved' | 'free'> {
    const total = sub.creditsGranted;
    // Au-delà de 20 séances, une barre est plus lisible que des pastilles.
    if (total > 20) return [];
    const free = Math.min(sub.creditsRemaining, total);
    const reserved = Math.min(sub.creditsReserved, total - free);
    const used = total - free - reserved;
    return [
      ...Array<'used'>(used).fill('used'),
      ...Array<'reserved'>(reserved).fill('reserved'),
      ...Array<'free'>(free).fill('free')
    ];
  }

  dotsLabel(sub: Subscription): string {
    return `${sub.creditsUsed} séances faites, ${sub.creditsReserved} réservées, ${sub.creditsRemaining} libres sur ${sub.creditsGranted}`;
  }

  percent(total: number, remaining: number): number {
    return total > 0 ? Math.round((remaining / total) * 100) : 0;
  }

  detailsOpen(subscriptionId: number): boolean {
    return this.openDetails().has(subscriptionId);
  }

  toggleDetails(subscriptionId: number): void {
    this.openDetails.update(open => {
      const next = new Set(open);
      if (!next.delete(subscriptionId)) next.add(subscriptionId);
      return next;
    });
  }
}
