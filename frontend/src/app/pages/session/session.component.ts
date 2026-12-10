import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
import { bookingCutoffReached, unavailableSessionLabel, remainingPlaces, sessionDate } from '../../models/session.model';
import { SessionsService } from '../../services/sessions.service';
import { AuthService } from '../../services/auth.service';

@Component({
  imports: [RouterLink],
  template: `
    <main class="page">
      <a routerLink="..">← Retour au planning</a>
      @let result = state();
      @if (result.kind === 'ready') {
        @let session = result.session;
        <h1>{{ session.activityName }}</h1>
        <dl>
          <dt>Horaire</dt><dd>{{ date(session.startsAtUtc) }}</dd>
          <dt>Durée</dt><dd>{{ session.durationMinutes }} min</dd>
          @if (session.coachName) { <dt>Coach</dt><dd>{{ session.coachName }}</dd> }
          @if (unavailableSessionLabel(session); as label) {
            <dt>Statut</dt><dd>{{ label }}</dd>
          } @else if (bookingCutoffReached(session.startsAtUtc)) {
            <dt>Statut</dt><dd>Délai de réservation dépassé</dd>
          } @else {
            <dt>Places restantes</dt><dd>{{ remainingPlaces(session) }} sur {{ session.capacity }}</dd>
            @if (isStaff()) {
              <a class="reserve-button" [routerLink]="['/admin/seances', session.id]">Inscrire un client</a>
            } @else if (remainingPlaces(session) > 0) {
              <a class="reserve-button" [routerLink]="['reserver']">Réserver cette séance</a>
            } @else {
              <a class="reserve-button" [routerLink]="['reserver']">Rejoindre la liste d’attente</a>
            }
          }
        </dl>
      } @else if (result.kind === 'error') {
        <p role="alert">{{ result.message }}</p>
      } @else {
        <p role="status">Chargement de la séance…</p>
      }
    </main>
  `,
  styles: `
    h1 { margin-top: 24px; }
    a { color: var(--accent); }
    dl { display: grid; grid-template-columns: auto 1fr; gap: 12px 20px; padding: 20px;
      background: white; border-radius: var(--corner-panel); }
    dt { font-weight: 700; }
    dd { margin: 0; }
    .reserve-button { grid-column: 1 / -1; display: inline-flex; justify-content: center; align-items: center;
      min-height: 48px; margin-top: 8px; padding: 0 20px; border-radius: 8px; background: var(--accent);
      color: white; font-weight: 700; text-decoration: none; }
    .reserve-button:hover { background: #075f75; }
    .full-message { grid-column: 1 / -1; margin: 8px 0 0; color: #854326; }
  `
})
export class SessionComponent {
  private readonly sessionsService = inject(SessionsService);
  readonly isStaff = inject(AuthService).isStaff;
  readonly bookingCutoffReached = bookingCutoffReached;
  readonly date = sessionDate;
  readonly unavailableSessionLabel = unavailableSessionLabel;
  readonly remainingPlaces = remainingPlaces;
  readonly state = toSignal(inject(ActivatedRoute).paramMap.pipe(
    switchMap(params => {
      const id = Number(params.get('id'));
      if (!Number.isSafeInteger(id) || id <= 0) {
        return of({ kind: 'error' as const, message: 'Cette séance est introuvable.' });
      }
      return this.sessionsService.getById(id).pipe(
        map(session => ({ kind: 'ready' as const, session })),
        catchError((error: HttpErrorResponse) => of({
          kind: 'error' as const,
          message: error.status === 404 ? 'Cette séance est introuvable.' : 'Impossible de charger la séance.'
        })),
        startWith({ kind: 'loading' as const })
      );
    })
  ), { initialValue: { kind: 'loading' as const } });
}
