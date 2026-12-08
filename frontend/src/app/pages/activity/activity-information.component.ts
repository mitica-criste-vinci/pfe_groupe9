import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ActivityPage, activityPages } from '../../config/activities';
import { AuthService } from '../../services/auth.service';
import { MyReservation, ReservationsService } from '../../services/reservations.service';

type ReservationPeriod = 'all' | 'upcoming' | 'past';

@Component({
  imports: [RouterLink],
  templateUrl: './activity-information.component.html',
  styleUrl: './activity-information.component.css'
})
export class ActivityInformationComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly reservationsService = inject(ReservationsService);
  readonly auth = inject(AuthService);
  readonly router = inject(Router);
  readonly activity = this.route.parent!.snapshot.data['activity'] as ActivityPage;
  readonly section = this.route.snapshot.routeConfig?.path;

  readonly reservations = signal<MyReservation[]>([]);
  readonly activityFilters = activityPages;
  readonly reservationPeriods = [
    { value: 'upcoming', label: 'À venir' },
    { value: 'past', label: 'Passées' },
    { value: 'all', label: 'Toutes' }
  ] as const;
  readonly selectedActivitySlugs = signal<string[]>(activityPages.map(activity => activity.slug));
  readonly selectedPeriod = signal<ReservationPeriod>('upcoming');
  readonly loadingReservations = signal(false);
  readonly reservationsError = signal('');
  readonly filteredReservations = computed(() => {
    const selectedNames = this.activityFilters
      .filter(activity => this.selectedActivitySlugs().includes(activity.slug))
      .map(activity => this.normalizeActivityName(activity.name));
    return this.reservations().filter(item => selectedNames.includes(this.normalizeActivityName(item.activityName)));
  });
  readonly upcomingReservations = computed(() => this.filteredReservations().filter(item =>
    new Date(item.startsAtUtc).getTime() >= Date.now() && !item.cancelledAtUtc
  ));
  readonly pastReservations = computed(() => this.filteredReservations().filter(item =>
    new Date(item.startsAtUtc).getTime() < Date.now() || !!item.cancelledAtUtc
  ));
  readonly showUpcomingReservations = computed(() => this.selectedPeriod() !== 'past');
  readonly showPastReservations = computed(() => this.selectedPeriod() !== 'upcoming');

  ngOnInit(): void {
    if (this.section === 'reservation' && this.auth.accessToken) this.loadReservations();
  }

  loadReservations(): void {
    this.loadingReservations.set(true);
    this.reservationsError.set('');
    this.reservationsService.getMine().subscribe({
      next: (items) => {
        this.reservations.set(items);
        this.loadingReservations.set(false);
      },
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 401) {
          this.auth.logout();
          return;
        }
        this.reservationsError.set('Impossible de charger vos réservations. Réessayez.');
        this.loadingReservations.set(false);
      }
    });
  }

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

  dayDate(value: string): string {
    return new Intl.DateTimeFormat('fr-BE', { weekday: 'long', day: 'numeric', month: 'long' })
      .format(new Date(value));
  }

  timeRange(value: string, durationMinutes: number): string {
    const start = new Date(value);
    const end = new Date(start.getTime() + durationMinutes * 60_000);
    const formatter = new Intl.DateTimeFormat('fr-BE', { hour: '2-digit', minute: '2-digit' });
    return `${formatter.format(start)} – ${formatter.format(end)}`;
  }

  reservationStatus(item: MyReservation): string {
    if (item.cancelledAtUtc || item.status.toLowerCase() === 'cancelled') return 'Annulée';
    if (item.attendanceStatus) return item.attendanceStatus === 'Present' ? 'Présent' : 'Absence enregistrée';
    return `Confirmée · ${item.partySize} ${item.partySize === 1 ? 'personne' : 'personnes'}`;
  }

  private normalizeActivityName(value: string): string {
    return value.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLocaleLowerCase('fr-BE').replace(/[^a-z0-9]/g, '');
  }
}
