import { Component, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { NgTemplateOutlet } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { switchMap } from 'rxjs';
import {
  ActivityAdmin, Adjustment, BoardFilter, CreateActivityRequest, PlanAdmin, PlanRequest, ScheduleAdmin, ScheduleChange,
  ScheduleRequest, SubscriptionBoard, SubscriptionRow, weekDays
} from '../../../models/manage.models';
import { ActivitiesService } from '../../../services/activities.service';
import { presentationOf } from '../../../config/activities';
import {
  PresentationDialogComponent, PresentationDialogData, PresentationDialogResult
} from '../presentation-dialog/presentation-dialog.component';
import { AdminService } from '../../../services/admin.service';
import { ManageService } from '../../../services/manage.service';
import {
  adjustmentReasonLabels, apiError, daysLeft, formatDate, formatDateTime, futureDate, methodLabels, money, validityLabel
} from '../../../utils/billing-format';
import {
  AdjustCreditsDialogComponent, AdjustCreditsDialogData, AdjustCreditsDialogResult
} from '../adjust-credits-dialog/adjust-credits-dialog.component';
import {
  ExtendSubscriptionDialogComponent, ExtendSubscriptionDialogData, ExtendSubscriptionDialogResult
} from '../extend-subscription-dialog/extend-subscription-dialog.component';
import { PlanDialogComponent, PlanDialogData } from '../plan-dialog/plan-dialog.component';
import { ActivityDialogComponent } from '../activity-dialog/activity-dialog.component';
import { ScheduleDialogComponent, ScheduleDialogData } from '../schedule-dialog/schedule-dialog.component';

type Tab = 'board' | 'catalog' | 'journal';

/** Un combiné : une paire d'activités et ses formules. */
interface ComboGroup { key: string; primaryId: number; secondaryId: number; name: string; plans: PlanAdmin[]; }

@Component({
  selector: 'app-subscriptions-admin',
  standalone: true,
  imports: [RouterLink, NgTemplateOutlet, MatSlideToggleModule],
  templateUrl: './subscriptions-admin.component.html',
  styleUrl: './subscriptions-admin.component.css'
})
export class SubscriptionsAdminComponent {
  private readonly manage = inject(ManageService);
  private readonly router = inject(Router);
  private readonly admin = inject(AdminService);
  private readonly dialog = inject(MatDialog);
  private readonly snack = inject(MatSnackBar);
  /** Menus, calendrier et pages publiques lisent cette liste : on la recharge après chaque changement. */
  private readonly activities = inject(ActivitiesService);

  readonly money = money;
  readonly formatDate = formatDate;
  readonly futureDate = futureDate;
  readonly formatDateTime = formatDateTime;
  readonly validityLabel = validityLabel;
  readonly daysLeft = daysLeft;
  readonly reasonLabels = adjustmentReasonLabels;
  readonly methodLabels = methodLabels as Record<string, string>;

  /** Deux pages partagent ce composant : le suivi des abonnements clients et le catalogue (activités, formules, horaires). */
  readonly section: 'subscriptions' | 'catalog' =
    inject(ActivatedRoute).snapshot.data['section'] === 'catalog' ? 'catalog' : 'subscriptions';
  readonly tab = signal<Tab>(this.section === 'catalog' ? 'catalog' : 'board');

  // ───── Abonnements ─────
  readonly filters: { key: BoardFilter; label: string; hint: string }[] = [
    { key: 'active', label: 'Actifs', hint: 'Valables avec des séances restantes' },
    { key: 'expiring', label: 'Expirent bientôt', hint: 'Dans les 14 prochains jours' },
    { key: 'lastCredit', label: 'Dernière séance', hint: 'Plus qu’une séance' },
    { key: 'exhausted', label: 'Épuisés', hint: 'Plus de séance, encore valables' },
    { key: 'expired', label: 'Expirés', hint: 'Date de fin dépassée' },
    { key: 'all', label: 'Tous', hint: '' }
  ];
  readonly filter = signal<BoardFilter>('active');
  readonly activityId = signal<number | null>(null);
  readonly search = signal('');
  readonly board = signal<SubscriptionBoard | null>(null);
  readonly boardError = signal('');
  readonly busy = signal(false);
  private searchTimer?: ReturnType<typeof setTimeout>;

  readonly followUp = computed(() => ['expiring', 'lastCredit', 'exhausted', 'expired'].includes(this.filter()));

  // ───── Formules ─────
  readonly catalog = signal<ActivityAdmin[]>([]);
  // ───── Sections repliables et filtre ─────
  /** Sections dépliées : 'a{id}' activité, 's{id}' son horaire, 'c{paire}' combiné. */
  readonly openSections = signal<ReadonlySet<string>>(new Set());
  readonly catalogFilter = signal('');
  private matches(name: string): boolean {
    const query = this.catalogFilter().trim().toLowerCase();
    return !query || name.toLowerCase().includes(query);
  }
  readonly filteredCatalog = computed(() => this.catalog().filter(activity => this.matches(activity.name)));
  readonly filteredCombos = computed(() => this.combos().filter(combo => this.matches(combo.name)));

  isOpen(key: string): boolean { return this.openSections().has(key); }
  syncOpen(key: string, event: Event): void {
    const open = (event.target as HTMLDetailsElement).open;
    if (open === this.isOpen(key)) return;
    this.openSections.update(set => { const next = new Set(set); if (open) next.add(key); else next.delete(key); return next; });
  }
  setAllOpen(open: boolean): void {
    this.openSections.set(open
      ? new Set([...this.filteredCatalog().map(a => 'a' + a.id), ...this.filteredCombos().map(c => 'c' + c.key)])
      : new Set());
  }

  /** « Lun 18:30 · Mar 17:45 … » pour l'en-tête repliable de l'horaire. */
  slotSummary(activity: ActivityAdmin): string {
    return activity.schedules.map(slot => `${this.dayLabel(slot.dayOfWeek).slice(0, 3)} ${slot.startTime}`).join(' · ');
  }
  /** Date de sortie à venir d'un combiné (la plus proche de ses formules). */
  comboRelease(combo: ComboGroup): string | null {
    return combo.plans.map(plan => futureDate(plan.availableFrom)).filter((date): date is string => !!date).sort()[0] ?? null;
  }
  cheapest(combo: ComboGroup): number { return Math.min(...combo.plans.map(plan => plan.priceCents)); }

  /** Les combinés, regroupés par paire d'activités : chacun a sa propre section. */
  readonly combos = computed<ComboGroup[]>(() => {
    const groups = new Map<string, ComboGroup>();
    for (const plan of this.catalog().flatMap(activity => activity.plans)) {
      if (!plan.secondaryActivityId) continue;
      const key = [plan.activityId, plan.secondaryActivityId].sort((a, b) => a - b).join('|');
      if (!groups.has(key)) {
        groups.set(key, {
          key, primaryId: plan.activityId, secondaryId: plan.secondaryActivityId,
          name: `${this.activityNameOf(plan.activityId)} + ${this.activityNameOf(plan.secondaryActivityId)}`, plans: []
        });
      }
      groups.get(key)!.plans.push(plan);
    }
    return [...groups.values()].sort((a, b) => a.name.localeCompare(b.name, 'fr'));
  });
  readonly renaming = signal<number | null>(null);
  readonly renameValue = signal('');

  // ───── Journal ─────
  readonly journal = signal<Adjustment[]>([]);

  constructor() {
    if (this.section === 'subscriptions') this.loadBoard();
    this.loadCatalog();
  }

  setTab(tab: Tab): void {
    this.tab.set(tab);
    if (tab === 'journal') this.loadJournal();
    if (tab === 'catalog') this.loadCatalog();
  }

  // ───── Abonnements ─────
  setFilter(filter: BoardFilter): void { this.filter.set(filter); this.loadBoard(); }
  setActivity(value: string): void { this.activityId.set(value ? Number(value) : null); this.loadBoard(); }
  onSearch(value: string): void {
    this.search.set(value);
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.loadBoard(), 250);
  }

  count(key: BoardFilter): number {
    const counts = this.board()?.counts;
    return counts ? counts[key] : 0;
  }

  loadBoard(): void {
    this.boardError.set('');
    this.manage.getBoard(this.filter(), this.activityId(), this.search()).subscribe({
      next: board => this.board.set(board),
      error: error => this.boardError.set(apiError(error))
    });
  }

  adjust(row: SubscriptionRow): void {
    this.dialog.open<AdjustCreditsDialogComponent, AdjustCreditsDialogData, AdjustCreditsDialogResult>(AdjustCreditsDialogComponent, {
      width: '480px',
      data: { clientName: row.clientName, planName: `${row.activityName} · ${row.planName}`, creditsRemaining: row.creditsRemaining, creditsTotal: row.creditsTotal }
    }).afterClosed().subscribe(result => {
      if (!result) return;
      this.busy.set(true);
      this.manage.adjustCredits(row.id, result.delta, result.reason, result.comment).subscribe({
        next: updated => { this.done(`${updated.clientName} : ${updated.creditsRemaining} séance(s) restante(s).`); },
        error: (error: HttpErrorResponse) => this.fail(error)
      });
    });
  }

  extend(row: SubscriptionRow): void {
    this.dialog.open<ExtendSubscriptionDialogComponent, ExtendSubscriptionDialogData, ExtendSubscriptionDialogResult>(ExtendSubscriptionDialogComponent, {
      width: '480px',
      data: { planName: `${row.activityName} · ${row.planName}`, expiresAtUtc: row.expiresAtUtc }
    }).afterClosed().subscribe(result => {
      if (!result) return;
      this.busy.set(true);
      this.admin.extendSubscription(row.id, result.days, result.reason, result.comment).subscribe({
        next: response => this.done(`${row.clientName} : valable jusqu’au ${formatDate(response.expiresAtUtc)}.`),
        error: (error: HttpErrorResponse) => this.fail(error)
      });
    });
  }

  /** Lien e-mail pré-rempli pour relancer un client (expiration proche, dernière séance…). */
  mailto(row: SubscriptionRow): string {
    const subject = `Kineline – votre abonnement ${row.activityName}`;
    const situation = row.state === 'Expired'
      ? `votre abonnement ${row.activityName} (${row.planName}) est arrivé à échéance le ${formatDate(row.expiresAtUtc)}`
      : row.creditsRemaining <= 0
        ? `vous avez utilisé toutes les séances de votre abonnement ${row.activityName}`
        : row.creditsRemaining === 1
          ? `il vous reste une dernière séance sur votre abonnement ${row.activityName}`
          : `votre abonnement ${row.activityName} se termine le ${formatDate(row.expiresAtUtc)} (encore ${row.creditsRemaining} séances)`;
    const body = `Bonjour ${row.clientName.split(' ')[0]},\n\nNous vous signalons que ${situation}.\n` +
      `Pour continuer vos séances, vous pouvez renouveler votre formule en ligne sur notre site ou directement à l’accueil du centre.\n\n` +
      `À bientôt dans l’eau !\nL’équipe Kineline Aqualine`;
    return `mailto:${row.clientEmail}?subject=${encodeURIComponent(subject)}&body=${encodeURIComponent(body)}`;
  }

  // ───── Formules & activités ─────
  loadCatalog(): void {
    this.manage.getCatalog().subscribe({ next: catalog => this.catalog.set(catalog), error: error => this.fail(error) });
  }

  /** Nouvelle activité complète : présentation, formules et horaire (voir ActivityDialogComponent). */
  openActivity(): void {
    this.dialog.open<ActivityDialogComponent, void, CreateActivityRequest>(ActivityDialogComponent, { width: '760px', maxWidth: '96vw' })
      .afterClosed().subscribe(request => {
        if (!request) return;
        this.manage.createActivity(request).subscribe({
          next: activity => {
            this.openSections.update(set => new Set(set).add('a' + activity.id));
            this.catalogChanged();
            this.snack.open(`« ${activity.name} » est en ligne : formules en vente et séances planifiées.`, 'OK', { duration: 6000 });
          },
          error: error => this.fail(error)
        });
      });
  }

  /** Éditeur de la page de présentation : part de la page actuelle (personnalisée ou par défaut). */
  openPresentation(activity: ActivityAdmin): void {
    this.dialog.open<PresentationDialogComponent, PresentationDialogData, PresentationDialogResult>(PresentationDialogComponent, {
      width: '1100px', maxWidth: '96vw',
      data: {
        activityName: activity.name,
        slug: activity.slug,
        presentation: activity.presentationDraft ?? activity.presentation ?? presentationOf(activity),
        defaultPresentation: presentationOf(activity),
        hasDraft: !!activity.presentationDraft,
        isActive: activity.isActive
      }
    }).afterClosed().subscribe(result => {
      if (!result) return;
      if (result.action === 'discard') {
        this.manage.discardPresentationDraft(activity.id).subscribe({
          next: () => { this.catalogChanged(); this.snack.open('Brouillon abandonné : la page publiée ne change pas.', 'OK', { duration: 5000 }); },
          error: error => this.fail(error)
        });
        return;
      }
      const saved = this.manage.savePresentationDraft(activity.id, result.presentation);
      const call = result.action === 'publish'
        ? saved.pipe(switchMap(() => this.manage.publishPresentation(activity.id)))
        : saved;
      call.subscribe({
        next: () => {
          this.catalogChanged();
          if (result.action === 'preview') {
            this.router.navigateByUrl(this.previewUrl(activity));
            return;
          }
          if (result.action === 'publish') {
            this.snack.open(activity.isActive ? 'Page publiée : les clients la voient maintenant.' : 'Page publiée : elle sera visible à l’ouverture de l’activité.',
              activity.isActive ? 'Voir' : 'Aperçu', { duration: 6000 })
              .onAction().subscribe(() => activity.isActive
                ? window.open(`/activites/${activity.slug}`, '_blank')
                : this.router.navigateByUrl(this.previewUrl(activity)));
          } else {
            this.snack.open('Brouillon enregistré : les clients voient toujours la page publiée.', 'Aperçu', { duration: 6000 })
              .onAction().subscribe(() => this.router.navigateByUrl(this.previewUrl(activity)));
          }
        },
        error: error => this.fail(error)
      });
    });
  }

  /** Aperçu réservé au gestionnaire : brouillon s'il y en a un, même pour une activité fermée. */
  previewUrl(activity: ActivityAdmin): string {
    return `/admin/catalogue/apercu/${activity.id}`;
  }

  dayLabel(day: number): string { return weekDays.find(item => item.value === day)?.label ?? ''; }

  openSchedule(activity: ActivityAdmin, schedule?: ScheduleAdmin): void {
    this.dialog.open<ScheduleDialogComponent, ScheduleDialogData, ScheduleRequest>(ScheduleDialogComponent, {
      width: '540px', maxWidth: '96vw',
      data: { activityId: activity.id, activityName: activity.name, schedule }
    }).afterClosed().subscribe(request => {
      if (!request) return;
      const call = schedule ? this.manage.updateSchedule(schedule.id, request) : this.manage.createSchedule(request);
      call.subscribe({ next: change => this.scheduleChanged(change), error: error => this.fail(error) });
    });
  }

  removeSchedule(activity: ActivityAdmin, schedule: ScheduleAdmin): void {
    if (!confirm(`Supprimer le créneau du ${this.dayLabel(schedule.dayOfWeek).toLowerCase()} à ${schedule.startTime} (${activity.name}) ? ` +
      'Les séances à venir sans inscrit seront retirées du calendrier.')) return;
    this.manage.deleteSchedule(schedule.id).subscribe({ next: change => this.scheduleChanged(change), error: error => this.fail(error) });
  }

  private scheduleChanged(change: ScheduleChange): void {
    this.loadCatalog();
    this.snack.open(change.message, 'OK', { duration: change.sessionsKeptWithBookings ? 10000 : 6000 });
  }

  private catalogChanged(): void {
    this.loadCatalog();
    void this.activities.loadCatalog();
  }

  activityNameOf(id: number | null | undefined): string {
    return this.catalog().find(activity => activity.id === id)?.name ?? '';
  }

  startRename(activity: ActivityAdmin): void { this.renaming.set(activity.id); this.renameValue.set(activity.name); }

  /** Date de lancement modifiée : vide = disponible tout de suite. */
  setLaunch(activity: ActivityAdmin, date: string): void {
    this.manage.updateActivity(activity.id, activity.name, activity.isActive, date || null).subscribe({
      next: () => {
        this.catalogChanged();
        this.snack.open(date && futureDate(date)
          ? `${activity.name} sera lancée le ${formatDate(date)} : annoncée aux clients, abonnements en prévente.`
          : `${activity.name} est disponible tout de suite.`, 'OK', { duration: 5000 });
      },
      error: error => { this.fail(error); this.loadCatalog(); }
    });
  }

  saveActivity(activity: ActivityAdmin, name: string, isActive: boolean): void {
    this.manage.updateActivity(activity.id, name.trim(), isActive, activity.startsOn ?? null).subscribe({
      next: () => { this.renaming.set(null); this.catalogChanged(); },
      error: error => this.fail(error)
    });
  }

  /** Formules d'une seule activité (les combinés ont leur propre section). */
  singlePlans(activity: ActivityAdmin): PlanAdmin[] { return activity.plans.filter(plan => !plan.secondaryActivityId); }

  openPlan(activity: ActivityAdmin, plan?: PlanAdmin): void {
    this.openPlanDialog({ activityId: activity.id, activityName: activity.name, plan }, plan);
  }

  /** Sans paire : nouveau combiné, le gestionnaire choisit les deux activités. */
  openCombo(combo: ComboGroup | null, plan?: PlanAdmin): void {
    this.openPlanDialog({
      plan,
      combo: {
        activities: this.catalog().map(activity => ({ id: activity.id, name: activity.name })),
        primaryId: combo?.primaryId ?? null, secondaryId: combo?.secondaryId ?? null
      }
    }, plan);
  }

  editPlan(plan: PlanAdmin): void {
    if (plan.secondaryActivityId) {
      const key = [plan.activityId, plan.secondaryActivityId].sort((a, b) => a - b).join('|');
      this.openCombo(this.combos().find(combo => combo.key === key) ?? null, plan);
      return;
    }
    const activity = this.catalog().find(a => a.id === plan.activityId);
    if (activity) this.openPlan(activity, plan);
  }

  private openPlanDialog(data: PlanDialogData, plan?: PlanAdmin): void {
    this.dialog.open<PlanDialogComponent, PlanDialogData, PlanRequest>(PlanDialogComponent, {
      width: '600px',
      data
    }).afterClosed().subscribe(request => {
      if (!request) return;
      const call = plan ? this.manage.updatePlan(plan.id, request) : this.manage.createPlan(request);
      call.subscribe({
        next: () => { this.loadCatalog(); this.snack.open(plan ? 'Formule mise à jour.' : 'Formule créée.', 'OK', { duration: 4000 }); },
        error: error => this.fail(error)
      });
    });
  }

  togglePlan(plan: PlanAdmin, isActive: boolean): void {
    this.manage.updatePlan(plan.id, {
      activityId: plan.activityId, secondaryActivityId: plan.secondaryActivityId ?? null, name: plan.name, creditsGranted: plan.creditsGranted,
      validityDays: plan.validityDays, priceCents: plan.priceCents, isActive, availableFrom: plan.availableFrom ?? null
    }).subscribe({ next: () => this.loadCatalog(), error: error => { this.fail(error); this.loadCatalog(); } });
  }

  removePlan(plan: PlanAdmin): void {
    const question = plan.soldCount > 0
      ? `« ${plan.name} » a déjà été vendue : elle sera retirée de la vente mais restera dans l’historique. Continuer ?`
      : `Supprimer définitivement « ${plan.name} » ?`;
    if (!confirm(question)) return;
    this.manage.removePlan(plan.id).subscribe({
      next: result => { this.loadCatalog(); this.snack.open(result.message, 'OK', { duration: 5000 }); },
      error: error => this.fail(error)
    });
  }

  perSession(plan: PlanAdmin): string { return money(Math.round(plan.priceCents / plan.creditsGranted)); }

  // ───── Journal ─────
  loadJournal(): void {
    this.manage.getJournal({ take: 200 }).subscribe({ next: entries => this.journal.set(entries), error: error => this.fail(error) });
  }

  // ───── Utilitaires ─────
  private done(message: string): void {
    this.busy.set(false);
    this.snack.open(message, 'OK', { duration: 5000 });
    this.loadBoard();
  }

  private fail(error: unknown): void {
    this.busy.set(false);
    this.snack.open(apiError(error), 'OK', { duration: 7000 });
  }

  value(event: Event): string { return (event.target as HTMLInputElement).value; }
}
