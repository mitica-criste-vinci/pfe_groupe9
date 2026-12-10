import { WaitlistsService } from '../../services/waitlists.service';
import { SessionStatus, unavailableSessionLabel } from '../../models/session.model';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, finalize, map, of, startWith, switchMap, tap } from 'rxjs';
import { activityPages } from '../../config/activities';
import { AuthService } from '../../services/auth.service';
import {
  ReservationOptions,
  ReservationPaymentMethod,
  ReservationsService
} from '../../services/reservations.service';

type ReservationPageState =
  | { kind: 'loading' }
  | { kind: 'ready'; options: ReservationOptions }
  | { kind: 'error'; message: string };

const sessionDate = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels', dateStyle: 'full'
});
const sessionTime = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels', hour: '2-digit', minute: '2-digit', hourCycle: 'h23'
});
const expiryDate = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels', dateStyle: 'medium'
});
const euro = new Intl.NumberFormat('fr-BE', { style: 'currency', currency: 'EUR' });

/** Une réservation compte au plus 16 personnes : le client et 15 invités. */
const MAX_INVITED = 15;

@Component({
  standalone: true,
  imports: [RouterLink],
  templateUrl: './reservation.component.html',
  styleUrl: './reservation.component.css'
})
export class ReservationComponent {
  readonly unavailableSessionLabel = unavailableSessionLabel;
  private readonly route = inject(ActivatedRoute);
  readonly router = inject(Router);
  private readonly reservations = inject(ReservationsService);
  private readonly waitlists = inject(WaitlistsService);
  readonly waitlistOffered = signal(false);
  readonly auth = inject(AuthService);
  readonly backUrl = this.router.url.split(/[?#]/, 1)[0].split('/').slice(0, -2).join('/') || '/calendrier';
  private readonly selection = signal<ReservationPaymentMethod>('Cash');
  readonly selectedMethod = this.selection.asReadonly();
  readonly selectedSubscriptionId = signal<number | null>(null);
  readonly submitting = signal(false);
  readonly redirecting = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly confirmation = signal<string | null>(null);
  /** Réservation sans compte : nombre de personnes, payées à l’accueil. */
  readonly partySize = signal(1);
  /** Client connecté : personnes invitées en plus de lui, payées en ligne à l’unité. */
  readonly invitedCount = signal(0);
  readonly guestFirstName = signal('');
  readonly guestLastName = signal('');
  readonly guestEmail = signal('');

  readonly state = toSignal(this.route.paramMap.pipe(
    switchMap(params => {
      const sessionId = Number(params.get('id'));
      if (!Number.isSafeInteger(sessionId) || sessionId <= 0) {
        return of<ReservationPageState>({ kind: 'error', message: 'Cette séance est introuvable.' });
      }

      return this.reservations.getOptions(sessionId).pipe(
        tap(options => {
          const firstSubscription = options.validSubscriptions[0];
          this.selectedSubscriptionId.set(firstSubscription?.id ?? null);
          this.selection.set(this.auth.user() ? 'Subscription' : 'Cash');
          this.errorMessage.set(null);
          this.confirmation.set(null);
          this.waitlistOffered.set(false);
          this.partySize.set(1);
          this.invitedCount.set(0);
        }),
        map((options): ReservationPageState => ({ kind: 'ready', options })),
        catchError((error: HttpErrorResponse) => of<ReservationPageState>({
          kind: 'error',
          message: error.status === 404
            ? 'Cette séance est introuvable.'
            : error.status === 401
              ? 'Connectez-vous pour réserver une séance.'
              : 'Impossible de charger les options de réservation.'
        })),
        startWith<ReservationPageState>({ kind: 'loading' })
      );
    })
  ), { initialValue: { kind: 'loading' } as ReservationPageState });

  readonly selectedSubscription = computed(() => {
    const state = this.state();
    if (state.kind !== 'ready') return null;
    return state.options.validSubscriptions.find(
      subscription => subscription.id === this.selectedSubscriptionId()
    ) ?? null;
  });

  /** Lien vers les formules de l’activité, quand le client n’a pas d’abonnement utilisable. */
  readonly plansFragment = computed(() => {
    const state = this.state();
    if (state.kind !== 'ready') return undefined;
    return activityPages().find(activity => activity.name === state.options.activityName)?.slug;
  });

  readonly availablePlaces = computed(() => {
    const state = this.state();
    if (state.kind !== 'ready') return 0;
    return Math.max(0, state.options.capacity - state.options.reservedCount);
  });

  readonly maxPartySize = computed(() => {
    const state = this.state();
    return state.kind === 'ready' ? Math.min(16, state.options.capacity) : 1;
  });

  /** On ne peut inviter que dans les places libres restantes, la sienne comprise. */
  readonly maxInvited = computed(() => Math.max(0, Math.min(MAX_INVITED, this.availablePlaces() - 1)));

  /** Places demandées : sans compte, le groupe ; connecté, soi-même et ses invités. */
  readonly requestedPlaces = computed(() => this.auth.user() ? 1 + this.invitedCount() : this.partySize());

  readonly needsWaitlist = computed(() => this.waitlistOffered() || this.requestedPlaces() > this.availablePlaces());

  readonly invitationTotalCents = computed(() => {
    const state = this.state();
    return state.kind === 'ready' ? state.options.oneShotPriceCents * this.invitedCount() : 0;
  });

  /** Sans abonnement : sa place et celles de ses invités, payées en ligne à l’unité. */
  readonly onlineTotalCents = computed(() => {
    const state = this.state();
    return state.kind === 'ready' ? state.options.oneShotPriceCents * (1 + this.invitedCount()) : 0;
  });

  joinWaitlist(): void {
    const state = this.state();
    if (state.kind !== 'ready' || this.submitting() || !this.auth.user()) return;
    this.errorMessage.set(null);
    this.submitting.set(true);
    // Liste d’attente : le client seul, avec son abonnement (les invités se paient au moment de réserver).
    this.waitlists.join({
      sessionId: state.options.sessionId, partySize: 1, paymentMethod: 'Subscription'
    }).pipe(finalize(() => this.submitting.set(false))).subscribe({
      next: () => this.confirmation.set('Votre inscription figure dans Mes réservations.'),
      error: (error: HttpErrorResponse) => this.errorMessage.set(this.readErrorMessage(error))
    });
  }

  readonly unavailableMessage = computed(() => {
    const state = this.state();
    if (state.kind !== 'ready') return null;
    if (state.options.cancellationReason)
      return `Cette séance est annulée. Motif : ${state.options.cancellationReason}`;
    if (state.options.status === SessionStatus.Closed) return "Cette séance est fermée.";
    if (new Date(state.options.startsAtUtc).getTime() <= Date.now() + 30 * 60_000)
      return "Les inscriptions ferment 30 minutes avant la séance.";
    if (state.options.status === SessionStatus.Cancelled)
      return 'Cette séance est annulée et ne peut plus être réservée.';
    return null;
  });

  changePartySize(delta: number): void {
    this.partySize.update(size => Math.min(this.maxPartySize(), 16, Math.max(1, size + delta)));
    this.errorMessage.set(null);
  }

  changeInvited(delta: number): void {
    this.invitedCount.update(count => Math.min(this.maxInvited(), Math.max(0, count + delta)));
    this.errorMessage.set(null);
  }

  dateTime(startsAtUtc: string, durationMinutes: number): string {
    const starts = new Date(startsAtUtc);
    const ends = new Date(starts.getTime() + durationMinutes * 60_000);
    return `${sessionDate.format(starts)} · ${sessionTime.format(starts)} – ${sessionTime.format(ends)}`;
  }

  subscriptionExpiry(value: string): string {
    return expiryDate.format(new Date(value));
  }

  price(amountCents: number): string {
    return euro.format(amountCents / 100);
  }

  invitedLabel(count: number): string {
    return count === 0 ? 'Aucune personne invitée' : count === 1 ? '1 personne invitée' : `${count} personnes invitées`;
  }

  confirmReservation(): void {
    const state = this.state();
    if (state.kind !== 'ready' || this.submitting() || this.requestedPlaces() > this.availablePlaces()) return;

    if (this.auth.user()) {
      this.confirmMemberReservation(state.options);
      return;
    }

    const firstName = this.guestFirstName().trim();
    const lastName = this.guestLastName().trim();
    const email = this.guestEmail().trim();
    if (!firstName || !lastName || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
      this.errorMessage.set('Saisissez un prénom, un nom et une adresse e-mail valide pour recevoir les informations du cours.');
      return;
    }

    this.errorMessage.set(null);
    this.submitting.set(true);
    this.reservations.create({
      sessionId: state.options.sessionId,
      paymentMethod: 'Cash',
      partySize: this.partySize(),
      guestFirstName: firstName,
      guestLastName: lastName,
      guestEmail: email
    }).pipe(
      finalize(() => this.submitting.set(false))
    ).subscribe({
      next: response => this.confirmation.set(
        `${response.partySize} place(s) réservée(s). Le paiement en espèces sera à régler à l’accueil.`),
      error: (error: HttpErrorResponse) => this.handleCreateError(error)
    });
  }

  /**
   * Client connecté : sa place est déduite de son abonnement. S’il invite des personnes,
   * la réservation est gardée et il est envoyé vers le paiement en ligne de leurs places.
   * Sans abonnement utilisable, il réserve puis paie en ligne toutes les places à l’unité.
   */
  private confirmMemberReservation(options: ReservationOptions): void {
    const subscription = this.selectedSubscription();
    const invited = this.invitedCount();
    this.errorMessage.set(null);
    this.submitting.set(true);
    this.reservations.create({
      sessionId: options.sessionId,
      paymentMethod: subscription ? 'Subscription' : 'Online',
      partySize: 1 + invited,
      invitedCount: invited,
      clientSubscriptionId: subscription?.id
    }).pipe(
      finalize(() => this.submitting.set(false))
    ).subscribe({
      next: response => {
        if (response.checkoutSessionId) {
          this.redirecting.set(true);
          void this.router.navigate(['/paiement', response.checkoutSessionId]);
          return;
        }
        this.confirmation.set('Votre place est réservée. 1 séance a été déduite de votre abonnement.');
      },
      error: (error: HttpErrorResponse) => this.handleCreateError(error)
    });
  }

  private handleCreateError(error: HttpErrorResponse): void {
    if (error.error?.code === 'session_full') this.waitlistOffered.set(true);
    this.errorMessage.set(this.readErrorMessage(error));
  }

  private readErrorMessage(error: HttpErrorResponse): string {
    const message = error.error?.message ?? error.error?.detail ?? error.error?.title;
    if (typeof message === 'string') return message;
    if (error.status === 401) return 'Connectez-vous pour réserver une séance.';
    return 'La réservation n’a pas pu être confirmée. Actualisez la page et réessayez.';
  }
}
