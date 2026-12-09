import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { activityById, activityPages } from '../../../config/activities';
import { Plan, PurchaseAvailability, Subscription, purchaseForPlan } from '../../../models/billing.models';
import { AuthService } from '../../../services/auth.service';
import { BillingService } from '../../../services/billing.service';
import { apiError, comboAnchor, comboPitch, formatDate, futureDate, money, validityLabel } from '../../../utils/billing-format';

interface PlanCard extends Plan {
  savingsCents: number;
  bestValue: boolean;
}

/** Une section de la page : une activité, ou les formules combinées. */
interface PlanSection {
  anchor: string;
  title: string;
  description: string;
  packs: PlanCard[];
  single: PlanCard | null;
  purchase: PurchaseAvailability | null;
  combo: boolean;
  /** Prévente : lancement à venir de l'activité (ou de l'une des deux pour un combiné). */
  launch: string | null;
  /** Accroche d'un nouveau combiné. */
  pitch: string | null;
}

/**
 * Toutes les formules sur une seule page : une section par activité, puis les combinés.
 * Chaque section a son ancre (/abonnements#aquabike) pour y arriver directement.
 */
@Component({
  selector: 'app-plans',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './plans.component.html',
  styleUrl: './plans.component.css'
})
export class PlansComponent {
  private readonly router = inject(Router);
  private readonly billing = inject(BillingService);
  readonly auth = inject(AuthService);

  readonly plans = signal<Plan[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly subscriptions = signal<Subscription[]>([]);
  readonly purchases = signal<PurchaseAvailability[]>([]);
  readonly payingPlanId = signal<number | null>(null);

  readonly money = money;
  readonly formatDate = formatDate;
  readonly futureDate = futureDate;
  readonly validityLabel = validityLabel;

  /** Abonnements en cours ou déjà achetés pour la suite. */
  readonly current = computed(() => this.subscriptions()
    .filter(sub => sub.state === 'Active' || sub.state === 'Upcoming')
    .sort((a, b) => a.startsAtUtc.localeCompare(b.startsAtUtc)));

  readonly sections = computed<PlanSection[]>(() => {
    const plans = this.plans();
    const sections: PlanSection[] = activityPages()
      .map(activity => {
        const own = plans.filter(plan => plan.activityId === activity.id && !plan.secondaryActivityId);
        const single = own.find(plan => plan.creditsGranted === 1) ?? null;
        return {
          anchor: activity.slug,
          title: activity.name,
          description: activity.summary,
          packs: this.toCards(own.filter(plan => plan.creditsGranted > 1), single),
          single: single ? this.toCards([single], null)[0] : null,
          purchase: purchaseForPlan(this.purchases(), { activityId: activity.id }),
          combo: false,
          launch: futureDate(activity.startsOn),
          pitch: null
        };
      })
      .filter(section => section.packs.length || section.single);

    // Une section par paire d’activités combinées (ex. Aquabike + Aquapower, Aquapower + Aquagym).
    const pairs = new Map<string, Plan[]>();
    for (const plan of plans.filter(item => !!item.secondaryActivityId)) {
      const key = comboAnchor(plan.activityId, plan.secondaryActivityId!);
      pairs.set(key, [...(pairs.get(key) ?? []), plan]);
    }
    for (const [anchor, combos] of pairs) {
      const names = [activityById(combos[0].activityId)?.name, activityById(combos[0].secondaryActivityId)?.name]
        .filter(Boolean).join(' et ') || combos[0].activityName.split(' + ').join(' et ');
      sections.push({
        anchor,
        title: `Combiné ${combos[0].activityName}`,
        description: `Les séances sont partagées moitié-moitié entre les deux activités. Un combiné remplace les abonnements `
          + `${names} : ils ne peuvent pas être en cours en même temps.`,
        packs: this.toCards(combos, null),
        single: null,
        purchase: purchaseForPlan(this.purchases(), combos[0]),
        combo: true,
        // Toutes les formules du combiné sortent le même jour : une seule annonce pour la section ;
        // sinon, chaque formule en prévente l'indique sur sa carte.
        launch: combos.every(plan => futureDate(plan.startsOn) && plan.startsOn === combos[0].startsOn) ? futureDate(combos[0].startsOn) : null,
        pitch: combos.some(plan => plan.isNew) ? comboPitch(combos, false) : null
      });
    }
    return sections;
  });

  constructor() {
    this.billing.getPlans().subscribe({
      next: plans => { this.plans.set(plans); this.loading.set(false); this.scrollToFragment(); },
      error: error => { this.error.set(apiError(error)); this.loading.set(false); }
    });

    if (this.auth.accessToken) {
      this.billing.getMine().subscribe({
        next: overview => {
          this.subscriptions.set(overview.subscriptions);
          this.purchases.set(overview.purchase);
        },
        error: () => undefined
      });
    }
  }

  /** « 5 Aquabike + 5 Aquapower » */
  comboLabel(plan: Plan): string {
    const [first, second] = plan.activityName.split(' + ');
    const half = plan.creditsGranted / 2;
    return `${half} ${first} + ${half} ${second}`;
  }

  remainingLabel(sub: Subscription): string {
    if (sub.parts?.length) return sub.parts.map(part => `${part.creditsRemaining} ${part.activityName}`).join(' · ');
    return `${sub.creditsRemaining} séance${sub.creditsRemaining > 1 ? 's' : ''} libre${sub.creditsRemaining > 1 ? 's' : ''}`;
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

  private toCards(plans: Plan[], single: Plan | null): PlanCard[] {
    const best = plans.reduce<Plan | null>(
      (acc, plan) => !acc || plan.pricePerSessionCents < acc.pricePerSessionCents ? plan : acc, null);
    return plans.map(plan => ({
      ...plan,
      bestValue: plans.length > 1 && plan.id === best?.id,
      savingsCents: single ? single.priceCents * plan.creditsGranted - plan.priceCents : 0
    }));
  }

  scrollTo(anchor: string): void {
    document.getElementById(anchor)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  /** Les sections n’existent qu’une fois les formules chargées : on défile alors vers l’ancre demandée. */
  private scrollToFragment(): void {
    const fragment = this.router.parseUrl(this.router.url).fragment;
    if (fragment) setTimeout(() => this.scrollTo(fragment));
  }
}
