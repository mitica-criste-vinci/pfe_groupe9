import { WaitlistsService } from '../../services/waitlists.service';
import { SessionStatus, unavailableSessionLabel } from '../../models/session.model';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, finalize, map, of, startWith, switchMap, tap } from 'rxjs';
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
  readonly errorMessage = signal<string | null>(null);
  readonly confirmation = signal<string | null>(null);
  readonly partySize = signal(1);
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
          this.selection.set(firstSubscription ? 'Subscription' : 'Cash');
          this.errorMessage.set(null);
          this.confirmation.set(null);
          this.waitlistOffered.set(false);
          this.partySize.set(1);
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

  readonly availablePlaces = computed(() => {
    const state = this.state();
    if (state.kind !== 'ready') return 0;
    return Math.max(0, state.options.capacity - state.options.reservedCount);
  });

  readonly maxPartySize = computed(() => {
    const state = this.state();
    return state.kind === 'ready' ? Math.min(16, state.options.capacity) : 1;
  });
  readonly needsWaitlist = computed(() => this.waitlistOffered() || this.partySize() > this.availablePlaces());

  joinWaitlist(): void {
    const state = this.state();
    if (state.kind !== 'ready' || this.submitting() || !this.auth.user()) return;
    this.errorMessage.set(null);
    this.submitting.set(true);
    this.waitlists.join({
      sessionId: state.options.sessionId, partySize: this.partySize(), paymentMethod: this.selectedMethod()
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

  selectSubscription(id: number): void {
    this.selectedSubscriptionId.set(id);
    this.selection.set('Subscription');
    this.errorMessage.set(null);
  }

  selectCash(): void {
    this.selection.set('Cash');
    this.errorMessage.set(null);
  }

  changePartySize(delta: number): void {
    this.partySize.update(size => Math.min(this.maxPartySize(), 16, Math.max(1, size + delta)));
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

  confirmReservation(): void {
    const state = this.state();
    if (state.kind !== 'ready' || this.submitting() || this.partySize() > this.availablePlaces()) return;

    const paymentMethod = this.selectedMethod();
    const subscriptionId = this.selectedSubscriptionId();
    if (paymentMethod === 'Subscription' && subscriptionId === null) {
      this.errorMessage.set('Choisissez un abonnement valide pour cette activité.');
      return;
    }
    const account = this.auth.user();
    if (!account && paymentMethod === 'Subscription') {
      this.errorMessage.set('La réservation avec abonnement nécessite un compte connecté.');
      return;
    }
    if (paymentMethod === 'Subscription' && (this.selectedSubscription()?.creditsRemaining ?? 0) < this.partySize()) {
      this.errorMessage.set('Cet abonnement ne contient pas assez de séances pour tout le groupe.');
      return;
    }
    const firstName = this.guestFirstName().trim();
    const lastName = this.guestLastName().trim();
    const email = this.guestEmail().trim();
    if (!account && (!firstName || !lastName || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email))) {
      this.errorMessage.set('Saisissez un prénom, un nom et une adresse e-mail valide pour recevoir les informations du cours.');
      return;
    }

    this.errorMessage.set(null);
    this.submitting.set(true);
    this.reservations.create({
      sessionId: state.options.sessionId,
      paymentMethod,
      partySize: this.partySize(),
      ...(!account ? { guestFirstName: firstName, guestLastName: lastName, guestEmail: email } : {}),
      ...(paymentMethod === 'Subscription' && subscriptionId !== null
        ? { clientSubscriptionId: subscriptionId }
        : {})
    }).pipe(
      finalize(() => this.submitting.set(false))
    ).subscribe({
      next: response => {
        this.confirmation.set(response.paymentMethod === 'Subscription'
          ? `${response.partySize} place(s) réservée(s). ${response.partySize} séance(s) ont été déduites de votre abonnement.`
          : `${response.partySize} place(s) réservée(s). Le paiement en espèces sera à régler à l’accueil.`);
      },
      error: (error: HttpErrorResponse) => {
        if (error.error?.code === 'session_full') this.waitlistOffered.set(true);
        this.errorMessage.set(this.readErrorMessage(error));
      }
    });
  }

  private readErrorMessage(error: HttpErrorResponse): string {
    const message = error.error?.message ?? error.error?.detail ?? error.error?.title;
    if (typeof message === 'string') return message;
    if (error.status === 401) return 'Connectez-vous pour réserver une séance.';
    return 'La réservation n’a pas pu être confirmée. Actualisez la page et réessayez.';
  }
}
