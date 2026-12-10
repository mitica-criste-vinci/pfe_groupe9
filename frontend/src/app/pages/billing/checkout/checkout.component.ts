import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { CheckoutInfo, Subscription } from '../../../models/billing.models';
import { AuthService } from '../../../services/auth.service';
import { BillingService } from '../../../services/billing.service';
import { activitySlug, apiError, formatDate, money, validityLabel } from '../../../utils/billing-format';

type Instrument = 'bancontact' | 'card';

const sessionFormat = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels', weekday: 'long', day: 'numeric', month: 'long', hour: '2-digit', minute: '2-digit'
});
type View = 'loading' | 'form' | 'processing' | 'paid' | 'failed' | 'closed' | 'notfound';

/**
 * Page de paiement simulée (prestataire « Fake »). Elle joue le rôle d’une page Stripe Checkout :
 * le client y arrive depuis le site, ou un proche y arrive en scannant le QR code de l’accueil.
 */
@Component({
  selector: 'app-checkout',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './checkout.component.html',
  styleUrl: './checkout.component.css'
})
export class CheckoutComponent {
  private readonly billing = inject(BillingService);
  private readonly auth = inject(AuthService);
  private readonly sessionId = inject(ActivatedRoute).snapshot.paramMap.get('sessionId')!;

  readonly info = signal<CheckoutInfo | null>(null);
  readonly view = signal<View>('loading');
  readonly instrument = signal<Instrument>('bancontact');
  readonly subscription = signal<Subscription | null>(null);
  readonly message = signal('');

  readonly money = money;
  readonly formatDate = formatDate;
  readonly validityLabel = validityLabel;

  readonly isQr = computed(() => this.info()?.method === 'QrCode');
  /** Paiement des personnes invitées à une réservation (et non achat d’un abonnement). */
  /** Paiement d'une réservation : invités d'un abonné, ou séance à l'unité sans abonnement. */
  readonly isReservation = computed(() => this.info()?.kind === 'Reservation' || this.info()?.kind === 'SingleSession');
  readonly isSingleSession = computed(() => this.info()?.kind === 'SingleSession');
  readonly isOwner = computed(() => !!this.auth.accessToken && !this.isQr());
  readonly slug = computed(() => {
    const sub = this.subscription();
    return sub ? activitySlug(sub.activityId) : undefined;
  });

  constructor() {
    this.billing.getCheckout(this.sessionId).subscribe({
      next: info => {
        this.info.set(info);
        this.view.set(info.status === 'Pending' ? 'form' : info.status === 'Paid' ? 'paid' : info.status === 'Failed' ? 'failed' : 'closed');
        this.message.set(info.failureReason ?? '');
      },
      error: () => this.view.set('notfound')
    });
  }

  sessionLabel(info: CheckoutInfo): string {
    return info.sessionStartsAtUtc ? sessionFormat.format(new Date(info.sessionStartsAtUtc)) : '';
  }

  pay(succeeded = true): void {
    this.view.set('processing');
    // Petit délai pour reproduire la validation bancaire.
    setTimeout(() => {
      this.billing.completeCheckout(this.sessionId, succeeded, this.instrument()).subscribe({
        next: result => {
          this.subscription.set(result.subscription);
          this.message.set(result.failureReason ?? '');
          this.view.set(result.status === 'Paid' ? 'paid' : result.status === 'Failed' ? 'failed' : 'closed');
        },
        error: error => { this.message.set(apiError(error)); this.view.set('failed'); }
      });
    }, 1400);
  }
}
