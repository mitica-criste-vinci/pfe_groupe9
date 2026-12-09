import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import QRCode from 'qrcode';
import {
  ClientBillingOverview, DailySummary, DeskClient, DeskNewClient, Plan, Subscription, purchaseForPlan
} from '../../models/billing.models';

/** Onglet de vente : une activité, ou un combiné de deux activités. */
interface SaleTab { key: string; activityId: number; secondaryActivityId: number | null; name: string; }

const tabKey = (activityId: number, secondaryActivityId?: number | null) => `${activityId}|${secondaryActivityId ?? ''}`;
import { AuthService } from '../../services/auth.service';
import { BillingService } from '../../services/billing.service';
import {
  activitySlug, apiError, formatDate, formatDateTime, methodLabels, money, validityLabel
} from '../../utils/billing-format';

type DeskMethod = 'Cash' | 'Card' | 'QrCode';

interface QrState { paymentId: number; url: string; image: string; expiresAtUtc: string; }

interface Receipt {
  subscription: Subscription;
  amountCents: number;
  method: DeskMethod;
  changeDueCents: number | null;
  paidAtUtc: string;
}

@Component({
  selector: 'app-desk',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './desk.component.html',
  styleUrl: './desk.component.css'
})
export class DeskComponent {
  private readonly billing = inject(BillingService);
  private readonly auth = inject(AuthService);

  /** Activités en vente, déduites des formules : une activité créée par un gestionnaire apparaît ici automatiquement. */
  readonly activities = computed(() => {
    const map = new Map<number, { id: number; name: string }>();
    for (const plan of this.plans()) {
      if (!plan.secondaryActivityId && !map.has(plan.activityId)) map.set(plan.activityId, { id: plan.activityId, name: plan.activityName });
    }
    return [...map.values()].sort((a, b) => a.id - b.id);
  });
  /** Onglets de vente : chaque activité, puis les combinés. */
  readonly tabs = computed<SaleTab[]>(() => {
    const tabs: SaleTab[] = this.activities().map(a => ({ key: tabKey(a.id), activityId: a.id, secondaryActivityId: null, name: a.name }));
    for (const plan of this.plans()) {
      const key = tabKey(plan.activityId, plan.secondaryActivityId);
      if (plan.secondaryActivityId && !tabs.some(tab => tab.key === key)) {
        tabs.push({ key, activityId: plan.activityId, secondaryActivityId: plan.secondaryActivityId, name: `Combiné ${plan.activityName}` });
      }
    }
    return tabs;
  });
  readonly money = money;
  readonly formatDate = formatDate;
  readonly formatDateTime = formatDateTime;
  readonly validityLabel = validityLabel;
  readonly methodLabels = methodLabels;
  readonly activitySlug = activitySlug;

  readonly isManager = computed(() => this.auth.user()?.roles.includes('Gestionnaire') ?? false);
  readonly staffName = computed(() => this.auth.user()?.firstName ?? '');
  readonly tab = signal<'sale' | 'summary'>('sale');

  // 1. Client
  readonly search = signal('');
  readonly results = signal<DeskClient[]>([]);
  readonly searching = signal(false);
  readonly searchError = signal('');
  readonly client = signal<ClientBillingOverview | null>(null);
  readonly creating = signal(false);
  readonly saving = signal(false);
  readonly createError = signal('');
  newClient: DeskNewClient = this.emptyClient();
  /** Identifiants à remettre au client juste après la création de sa fiche. */
  readonly credentials = signal<{ login: string; password: string } | null>(null);
  readonly maxBirthDate = this.todayIso();

  // 2. Formule
  readonly plans = signal<Plan[]>([]);
  readonly tabKey = signal<string>(tabKey(1));
  readonly saleTab = computed(() => this.tabs().find(item => item.key === this.tabKey()) ?? null);
  readonly planId = signal<number | null>(null);

  // 3. Paiement
  readonly method = signal<DeskMethod | null>(null);
  readonly cashReceived = signal<number | null>(null);
  readonly submitting = signal(false);
  readonly error = signal('');
  readonly qr = signal<QrState | null>(null);
  readonly qrStatus = signal<'waiting' | 'failed' | 'expired'>('waiting');

  // 4. Reçu
  readonly receipt = signal<Receipt | null>(null);

  // Caisse du jour
  readonly summaryDate = signal(this.todayIso());
  readonly summary = signal<DailySummary | null>(null);
  readonly summaryError = signal('');

  readonly activeByActivity = computed(() => {
    const map = new Map<number, Subscription>();
    for (const sub of this.client()?.subscriptions ?? []) {
      if (sub.state !== 'Active') continue;
      map.set(sub.activityId, sub);
      if (sub.secondaryActivityId) map.set(sub.secondaryActivityId, sub);
    }
    return map;
  });
  /** Règle d’achat calculée par le serveur pour l’onglet choisi (achat normal, anticipé ou bloqué). */
  readonly purchase = computed(() => {
    const tab = this.saleTab();
    return tab ? purchaseForPlan(this.client()?.purchase, tab) : null;
  });
  readonly blockingSubscription = computed(() => {
    const purchase = this.purchase();
    return purchase && !purchase.canBuy ? purchase : null;
  });
  readonly activityPlans = computed(() =>
    this.plans().filter(plan => tabKey(plan.activityId, plan.secondaryActivityId) === this.tabKey()));
  readonly plan = computed(() => this.plans().find(plan => plan.id === this.planId()) ?? null);
  readonly changeDue = computed(() => {
    const plan = this.plan();
    const received = this.cashReceived();
    if (!plan || received == null) return null;
    return Math.round(received * 100) - plan.priceCents;
  });
  readonly cashSuggestions = computed(() => {
    const plan = this.plan();
    if (!plan) return [];
    const euros = plan.priceCents / 100;
    const notes = [5, 10, 20, 50, 100].map(step => Math.ceil(euros / step) * step);
    return [...new Set([euros, ...notes])].filter(v => v >= euros).sort((a, b) => a - b).slice(0, 4);
  });
  readonly step = computed(() => this.receipt() ? 4 : !this.client() ? 1 : !this.plan() ? 2 : 3);

  private searchTimer?: ReturnType<typeof setTimeout>;
  private pollTimer?: ReturnType<typeof setInterval>;

  constructor() {
    this.billing.getPlans().subscribe({
      next: plans => { this.plans.set(plans); const first = this.tabs()[0]; if (first) this.tabKey.set(first.key); }
    });
    inject(DestroyRef).onDestroy(() => { this.stopPolling(); clearTimeout(this.searchTimer); });
  }

  // ───── Client ─────
  onSearch(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchTimer);
    this.searchError.set('');
    if (value.trim().length < 2) { this.results.set([]); return; }
    this.searchTimer = setTimeout(() => {
      this.searching.set(true);
      this.billing.searchClients(value.trim()).subscribe({
        next: results => { this.results.set(results); this.searching.set(false); },
        error: error => { this.searchError.set(apiError(error)); this.searching.set(false); }
      });
    }, 250);
  }

  selectClient(client: DeskClient): void {
    this.credentials.set(null);
    this.creating.set(false);
    this.resetSale();
    this.billing.getClient(client.id).subscribe({
      next: overview => {
        this.client.set(overview);
        // On propose d’emblée la première activité pour laquelle le client peut acheter.
        const list = this.tabs();
        const free = list.find(tab => purchaseForPlan(overview.purchase, tab)?.canBuy !== false);
        const first = free ?? list[0];
        if (first) this.tabKey.set(first.key);
      },
      error: error => this.searchError.set(apiError(error))
    });
  }

  // ───── Nouveau client ─────
  openCreate(): void {
    this.newClient = this.emptyClient();
    const words = this.search().trim().split(/\s+/).filter(Boolean);
    const query = this.search().trim();
    if (query.includes('@')) this.newClient.email = query;
    else if (words.length >= 2) { this.newClient.lastName = words[0]; this.newClient.firstName = words.slice(1).join(' '); }
    else if (words.length === 1) this.newClient.lastName = words[0];
    this.createError.set('');
    this.creating.set(true);
  }

  createClient(): void {
    if (this.saving()) return;
    this.saving.set(true);
    this.createError.set('');
    const c = this.newClient;
    this.billing.createClient({ ...c, email: c.email.trim(), phone: c.phone.trim() || null }).subscribe({
      next: created => {
        this.saving.set(false);
        this.creating.set(false);
        this.selectClient(created.client);
        this.credentials.set({ login: created.login, password: created.temporaryPassword });
      },
      error: error => { this.saving.set(false); this.createError.set(apiError(error)); }
    });
  }

  private emptyClient(): DeskNewClient {
    return { firstName: '', lastName: '', birthDate: '', address: '', email: '', phone: '' };
  }

  changeClient(): void {
    this.credentials.set(null);
    this.resetSale();
    this.client.set(null);
  }

  // ───── Formule ─────
  selectTab(key: string): void {
    if (this.qr()) return;
    this.tabKey.set(key);
    this.planId.set(null);
    this.method.set(null);
    this.error.set('');
  }

  selectPlan(plan: Plan): void {
    if (this.qr() || this.blockingSubscription()) return;
    this.planId.set(plan.id);
    this.method.set(null);
    this.cashReceived.set(null);
    this.error.set('');
  }

  // ───── Paiement ─────
  chooseMethod(method: DeskMethod): void {
    if (this.qr()) return;
    this.method.set(method);
    this.error.set('');
    if (method === 'QrCode') this.startQr();
  }

  confirmDeskPayment(): void {
    const client = this.client();
    const plan = this.plan();
    const method = this.method();
    if (!client || !plan || (method !== 'Cash' && method !== 'Card')) return;
    if (method === 'Cash' && this.changeDue() != null && this.changeDue()! < 0) {
      this.error.set('Le montant reçu est inférieur au prix.');
      return;
    }

    this.submitting.set(true);
    this.error.set('');
    const received = this.cashReceived();
    this.billing.sell({
      userId: client.client.id,
      planId: plan.id,
      method,
      cashReceivedCents: method === 'Cash' && received != null ? Math.round(received * 100) : null
    }).subscribe({
      next: response => {
        this.submitting.set(false);
        this.receipt.set({
          subscription: response.subscription,
          amountCents: response.payment.amountCents,
          method,
          changeDueCents: response.changeDueCents,
          paidAtUtc: response.payment.paidAtUtc ?? new Date().toISOString()
        });
      },
      error: error => { this.submitting.set(false); this.error.set(apiError(error)); }
    });
  }

  private startQr(): void {
    const client = this.client();
    const plan = this.plan();
    if (!client || !plan) return;
    this.submitting.set(true);
    this.billing.startQr(client.client.id, plan.id).subscribe({
      next: async checkout => {
        const image = await QRCode.toDataURL(checkout.checkoutUrl, {
          width: 320, margin: 1, errorCorrectionLevel: 'M', color: { dark: '#0b3b47', light: '#ffffff' }
        });
        this.qr.set({ paymentId: checkout.paymentId, url: checkout.checkoutUrl, image, expiresAtUtc: checkout.expiresAtUtc });
        this.qrStatus.set('waiting');
        this.submitting.set(false);
        this.startPolling(checkout.paymentId);
      },
      error: error => { this.submitting.set(false); this.method.set(null); this.error.set(apiError(error)); }
    });
  }

  private startPolling(paymentId: number): void {
    this.stopPolling();
    this.pollTimer = setInterval(() => {
      this.billing.getPaymentStatus(paymentId).subscribe({
        next: status => {
          if (status.status === 'Paid' && status.subscription) {
            this.stopPolling();
            this.receipt.set({
              subscription: status.subscription,
              amountCents: status.amountCents,
              method: 'QrCode',
              changeDueCents: null,
              paidAtUtc: status.paidAtUtc ?? new Date().toISOString()
            });
            this.qr.set(null);
          } else if (status.status === 'Failed') {
            this.stopPolling();
            this.qrStatus.set('failed');
            this.error.set(status.failureReason ?? 'Le paiement a été refusé.');
          } else if (status.status === 'Expired' || status.status === 'Cancelled') {
            this.stopPolling();
            this.qrStatus.set('expired');
          }
        }
      });
    }, 2000);
  }

  cancelQr(): void {
    const qr = this.qr();
    this.stopPolling();
    if (qr && this.qrStatus() === 'waiting') this.billing.cancelPending(qr.paymentId).subscribe({ error: () => undefined });
    this.qr.set(null);
    this.method.set(null);
    this.error.set('');
  }

  openQrLink(): void {
    const qr = this.qr();
    if (qr) window.open(qr.url, '_blank', 'noopener');
  }

  // ───── Après la vente ─────
  sameClientAgain(): void {
    const client = this.client();
    this.resetSale();
    if (client) this.billing.getClient(client.client.id).subscribe({ next: overview => this.client.set(overview) });
  }

  newSale(): void {
    this.credentials.set(null);
    this.resetSale();
    this.client.set(null);
    this.search.set('');
    this.results.set([]);
  }

  private resetSale(): void {
    this.stopPolling();
    this.receipt.set(null);
    this.qr.set(null);
    this.planId.set(null);
    this.method.set(null);
    this.cashReceived.set(null);
    this.error.set('');
  }

  private stopPolling(): void {
    if (this.pollTimer) clearInterval(this.pollTimer);
    this.pollTimer = undefined;
  }

  // ───── Caisse du jour (gestionnaire) ─────
  showSummary(): void {
    this.tab.set('summary');
    this.loadSummary();
  }

  loadSummary(): void {
    this.summaryError.set('');
    this.billing.getSummary(this.summaryDate()).subscribe({
      next: summary => this.summary.set(summary),
      error: error => this.summaryError.set(apiError(error))
    });
  }

  private todayIso(): string {
    return new Intl.DateTimeFormat('fr-CA', { timeZone: 'Europe/Brussels' }).format(new Date());
  }

  methodLabel(label: string): string {
    return (methodLabels as Record<string, string>)[label] ?? label;
  }
}
