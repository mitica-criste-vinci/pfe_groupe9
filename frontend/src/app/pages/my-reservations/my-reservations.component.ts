import { forkJoin, finalize } from 'rxjs';
import { WaitlistEntry, WaitlistEntryStatus } from '../../models/waitlist-entry.model';
import { WaitlistsService } from '../../services/waitlists.service';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatDialog } from '@angular/material/dialog';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivityPage, activityPages } from '../../config/activities';
import { AuthService } from '../../services/auth.service';
import { MyReservation, ReservationsService } from '../../services/reservations.service';
import {
  CancelReservationDialogComponent,
  CancelReservationDialogData
} from './cancel-reservation-dialog.component';

type ReservationPeriod = 'all' | 'upcoming' | 'past';

const cancellationDeadlineFormatter = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels',
  dateStyle: 'medium',
  timeStyle: 'short'
});

@Component({
  imports: [RouterLink],
  templateUrl: './my-reservations.component.html',
  styleUrl: './my-reservations.component.css'
})
export class MyReservationsComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly reservationsService = inject(ReservationsService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  readonly auth = inject(AuthService);
  readonly router = inject(Router);
  readonly activity = this.route.parent?.snapshot.data['activity'] as ActivityPage | undefined;
  readonly calendarLink = this.activity ? ['/activites', this.activity.slug, 'calendrier'] : ['/calendrier'];

  private readonly waitlistsService = inject(WaitlistsService);
  readonly waitlists = signal<WaitlistEntry[]>([]);
  readonly changingEntry = signal(false);
  readonly entryStatus = WaitlistEntryStatus;
  readonly waitlistLabels: Record<WaitlistEntryStatus, string> = {
    Registered: 'En attente',
    Accepted: 'Réservation confirmée',
    Canceled: 'Inscription annulée',
    Failed: 'Aucune réservation obtenue'
  };

  changeWaitlist(entry: WaitlistEntry): void {
    if (this.changingEntry()) return;
    this.changingEntry.set(true);
    const change = entry.canRestore ? this.waitlistsService.restore(entry.id) : this.waitlistsService.cancel(entry.id);
    change.pipe(finalize(() => this.changingEntry.set(false))).subscribe({
      next: () => this.loadReservations(),
      error: (error: HttpErrorResponse) => {
        this.snackBar.open(error.error?.message ?? 'Impossible de modifier cette inscription.', 'OK');
        this.loadReservations();
      }
    });
  }

  readonly reservations = signal<MyReservation[]>([]);
  readonly loadingReservations = signal(false);
  readonly reservationsError = signal('');
  readonly cancellingReservationId = signal<number | null>(null);

  // Filtres : activités (plusieurs au choix) et période (à venir, passées ou toutes).
  readonly activityFilters = activityPages;
  readonly reservationPeriods = [
    { value: 'upcoming', label: 'À venir' },
    { value: 'past', label: 'Passées' },
    { value: 'all', label: 'Toutes' }
  ] as const;
  /** Depuis la page d’une activité, seule celle-ci est cochée au départ ; sinon toutes. */
  readonly selectedActivitySlugs = signal<string[]>(
    this.activity ? [this.activity.slug] : activityPages().map(activity => activity.slug));
  readonly selectedPeriod = signal<ReservationPeriod>('upcoming');
  readonly showUpcomingReservations = computed(() => this.selectedPeriod() !== 'past');
  readonly showPastReservations = computed(() => this.selectedPeriod() !== 'upcoming');

  private readonly selectedActivityNames = computed(() => this.activityFilters()
    .filter(activity => this.selectedActivitySlugs().includes(activity.slug))
    .map(activity => normalizeActivityName(activity.name)));
  private readonly filteredReservations = computed(() => this.reservations()
    .filter(item => this.selectedActivityNames().includes(normalizeActivityName(item.activityName))));
  readonly filteredWaitlists = computed(() => this.waitlists()
    .filter(entry => this.selectedActivityNames().includes(normalizeActivityName(entry.activityName))));

  readonly upcomingReservations = computed(() => this.filteredReservations().filter(item =>
    new Date(item.startsAtUtc).getTime() >= Date.now() && !item.cancelledAtUtc
  ));
  readonly pastReservations = computed(() => this.filteredReservations().filter(item =>
    new Date(item.startsAtUtc).getTime() < Date.now() || !!item.cancelledAtUtc
  ));

  toggleActivityFilter(slug: string): void {
    this.selectedActivitySlugs.update(selected => selected.includes(slug)
      ? selected.filter(activitySlug => activitySlug !== slug)
      : [...selected, slug]);
  }

  isActivitySelected(slug: string): boolean {
    return this.selectedActivitySlugs().includes(slug);
  }

  selectPeriod(period: ReservationPeriod): void {
    this.selectedPeriod.set(period);
  }

  ngOnInit(): void {
    if (this.auth.accessToken) this.loadReservations();
  }

  loadReservations(): void {
    this.loadingReservations.set(true);
    this.reservationsError.set('');
    forkJoin({ reservations: this.reservationsService.getMine(), waitlists: this.waitlistsService.mine() }).subscribe({
      next: (items) => {
        // Tout est chargé : les filtres d’activité choisissent ce qui est affiché.
        this.reservations.set(items.reservations);
        this.waitlists.set(items.waitlists);
        this.loadingReservations.set(false);
      },
      error: () => {
        this.reservationsError.set('Impossible de charger vos réservations. Réessayez.');
        this.loadingReservations.set(false);
      }
    });
  }

  dayDate(value: string): string {
    return new Intl.DateTimeFormat('fr-BE', {
      timeZone: 'Europe/Brussels',
      weekday: 'long',
      day: 'numeric',
      month: 'long'
    })
      .format(new Date(value));
  }

  timeRange(value: string, durationMinutes: number): string {
    const start = new Date(value);
    const end = new Date(start.getTime() + durationMinutes * 60_000);
    const formatter = new Intl.DateTimeFormat('fr-BE', {
      timeZone: 'Europe/Brussels',
      hour: '2-digit',
      minute: '2-digit'
    });
    return `${formatter.format(start)} – ${formatter.format(end)}`;
  }

  reservationStatus(item: MyReservation): string {
    if (item.status === 'LateCancelled') return 'Annulée hors délai · séance décomptée';
    if (item.cancelledAtUtc || item.status.toLowerCase() === 'cancelled') return 'Annulée';
    if (item.attendanceStatus) return item.attendanceStatus === 'Present' ? 'Présent' : 'Absence enregistrée';
    const guests = item.invitedCount === 1 ? '1 invité' : `${item.invitedCount} invités`;
    if (item.status === 'PendingPayment') return `En attente du paiement de vos invités · vous + ${guests}`;
    if (item.invitedCount > 0) return `Confirmée · vous + ${guests}`;
    return `Confirmée · ${item.partySize} ${item.partySize === 1 ? 'personne' : 'personnes'}`;
  }

  /** Identifiant de la page de paiement des invités, pour la rouvrir. */
  checkoutSessionId(item: MyReservation): string | null {
    if (item.status !== 'PendingPayment' || !item.checkoutUrl) return null;
    return item.checkoutUrl.split('/').pop() ?? null;
  }

  cancellationDeadline(value: string): string {
    return cancellationDeadlineFormatter.format(new Date(value));
  }

  cancellationAvailability(item: MyReservation): string {
    if (item.canCancel && !item.usesSubscription && item.paidUnitCents > 0)
      return "Séance payée à l'unité : non remboursable si vous annulez.";
    if (item.canCancel && item.cancellationIsLate)
      return item.usesSubscription
        ? "Délai d'annulation dépassé : en annulant, la séance reste décomptée."
        : "Délai d'annulation dépassé.";
    if (item.canCancel)
      return `Annulation gratuite jusqu'au ${this.cancellationDeadline(item.cancellationDeadlineUtc)}`;
    return "L'annulation n'est pas disponible pour cette séance.";
  }

  cancelReservation(item: MyReservation): void {
    if (!item.canCancel || this.cancellingReservationId() !== null) return;

    const dialogRef = this.dialog.open<
      CancelReservationDialogComponent, CancelReservationDialogData, boolean
    >(CancelReservationDialogComponent, {
      data: {
        activityName: item.activityName,
        sessionLabel: `${this.dayDate(item.startsAtUtc)} · ${this.timeRange(item.startsAtUtc, item.durationMinutes)}`,
        usesSubscription: item.usesSubscription,
        partySize: item.partySize,
        late: item.cancellationIsLate,
        deadlineLabel: this.cancellationDeadline(item.cancellationDeadlineUtc),
        paidUnitCents: item.paidUnitCents
      }
    });

    dialogRef.afterClosed().subscribe(confirmed => {
      if (confirmed !== true) return;

      this.cancellingReservationId.set(item.reservationId);
      this.reservationsService.cancel(item.reservationId).subscribe({
        next: (response) => {
          this.cancellingReservationId.set(null);
          this.snackBar.open(response?.message ?? 'Réservation annulée.', 'OK',
            { duration: response?.creditLost ? 9000 : 5000 });
          this.loadReservations();
        },
        error: (error: HttpErrorResponse) => {
          this.cancellingReservationId.set(null);
          const message = (error.error as { message?: string } | null)?.message;
          this.snackBar.open(
            message ?? "Impossible d'annuler cette réservation.", 'OK', { duration: 7000 });
          this.loadReservations();
        }
      });
    });
  }
}

function normalizeActivityName(value: string): string {
  return value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLocaleLowerCase('fr-BE').replace(/[^a-z0-9]/g, '');
}
