import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ActivityPage } from '../../../config/activities';
import { Plan, PurchaseAvailability, Subscription, purchaseForPlan } from '../../../models/billing.models';
import { AuthService } from '../../../services/auth.service';
import { BillingService } from '../../../services/billing.service';
import { apiError, daysLeft, formatDate, money, validityLabel } from '../../../utils/billing-format';

interface PlanCard extends Plan {
  savingsCents: number;
  bestValue: boolean;
  single: boolean;
}

@Component({
  selector: 'app-plans',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './plans.component.html',
  styleUrl: './plans.component.css'
})
export class PlansComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly billing = inject(BillingService);
  readonly auth = inject(AuthService);

  readonly activity = this.route.parent!.snapshot.data['activity'] as ActivityPage;
  readonly plans = signal<Plan[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly activeSubscription = signal<Subscription | null>(null);
  readonly purchases = signal<PurchaseAvailability[]>([]);
  /** Achat d’une formule de cette activité seule. */
  readonly purchase = computed(() => purchaseForPlan(this.purchases(), { activityId: this.activity.id }));
  /** Achat bloqué : abonnement en cours hors de la fenêtre d’achat anticipé, ou suivant déjà acheté. */
  readonly purchaseBlocked = computed(() => this.purchase()?.canBuy === false);
  readonly payingPlanId = signal<number | null>(null);

  readonly money = money;
  readonly formatDate = formatDate;
  readonly validityLabel = validityLabel;
  readonly daysLeft = daysLeft;

  readonly cards = computed<PlanCard[]>(() => {
    const plans = this.plans().filter(plan => !plan.secondaryActivityId);
    const single = plans.find(plan => plan.creditsGranted === 1);
    const multi = plans.filter(plan => plan.creditsGranted > 1);
    const best = multi.reduce<Plan | null>((acc, plan) => !acc || plan.pricePerSessionCents < acc.pricePerSessionCents ? plan : acc, null);
    return plans.map(plan => ({
      ...plan,
      single: plan.creditsGranted === 1,
      bestValue: plan.id === best?.id,
      savingsCents: single && plan.creditsGranted > 1 ? single.priceCents * plan.creditsGranted - plan.priceCents : 0
    }));
  });
  readonly singlePlan = computed(() => this.cards().find(card => card.single) ?? null);
  readonly packPlans = computed(() => this.cards().filter(card => !card.single));

  /** Formules combinées (ex. 5 Aquabike + 5 Aquapower), proposées sur les pages des deux activités. */
  readonly comboPlans = computed(() => this.plans().filter(plan => !!plan.secondaryActivityId));
  readonly comboPurchase = computed(() => {
    const first = this.comboPlans()[0];
    return first ? purchaseForPlan(this.purchases(), first) : null;
  });
  readonly comboBlocked = computed(() => this.comboPurchase()?.canBuy === false);
  /** Séances libres pour cette activité dans l’abonnement en cours (moitié concernée pour un combiné). */
  readonly remainingHere = computed(() => {
    const current = this.activeSubscription();
    if (!current) return 0;
    return current.parts?.find(part => part.activityId === this.activity.id)?.creditsRemaining ?? current.creditsRemaining;
  });

  /** « 5 Aquabike + 5 Aquapower » */
  comboLabel(plan: Plan): string {
    const [first, second] = plan.activityName.split(' + ');
    const half = plan.creditsGranted / 2;
    return `${half} ${first} + ${half} ${second}`;
  }

  constructor() {
    this.billing.getPlans(this.activity.id).subscribe({
      next: plans => { this.plans.set(plans); this.loading.set(false); },
      error: error => { this.error.set(apiError(error)); this.loading.set(false); }
    });

    if (this.auth.accessToken) {
      this.billing.getMine().subscribe({
        next: overview => {
          this.activeSubscription.set(
            overview.subscriptions.find(s => s.state === 'Active'
              && (s.activityId === this.activity.id || s.secondaryActivityId === this.activity.id)) ?? null);
          this.purchases.set(overview.purchase);
        },
        error: () => undefined
      });
    }
  }

  pay(plan: Plan): void {
    if (!this.auth.accessToken) {
      void this.router.navigate(['/connexion'], { queryParams: { redirectTo: this.router.url } });
      return;
    }
    this.error.set('');
    this.payingPlanId.set(plan.id);
    this.billing.startCheckout(plan.id).subscribe({
      next: checkout => void this.router.navigate(['/paiement', checkout.sessionId]),
      error: error => { this.error.set(apiError(error)); this.payingPlanId.set(null); }
    });
  }
}
