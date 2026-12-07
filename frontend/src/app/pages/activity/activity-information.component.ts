import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ActivityPage } from '../../config/activities';
import { AuthService } from '../../services/auth.service';
import { MyReservation, ReservationsService } from '../../services/reservations.service';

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
  readonly loadingReservations = signal(false);
  readonly reservationsError = signal('');
  readonly upcomingReservations = computed(() => this.reservations().filter(item =>
    new Date(item.startsAtUtc).getTime() >= Date.now() && !item.cancelledAtUtc
  ));
  readonly pastReservations = computed(() => this.reservations().filter(item =>
    new Date(item.startsAtUtc).getTime() < Date.now() || !!item.cancelledAtUtc
  ));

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
      error: () => {
        this.reservationsError.set('Impossible de charger vos réservations. Réessayez.');
        this.loadingReservations.set(false);
      }
    });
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
}
