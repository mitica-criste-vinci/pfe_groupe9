import { TitleCasePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { ActivatedRoute, Router } from '@angular/router';
import { EMPTY, Subject, catchError, switchMap } from 'rxjs';
import { Activity, Session, SessionFilters } from '../../models/session.model';
import { AuthService } from '../../services/auth.service';
import { SessionsService } from '../../services/sessions.service';

@Component({
  standalone: true,
  imports: [ReactiveFormsModule, MatButtonModule, TitleCasePipe],
  templateUrl: './sessions.component.html',
  styleUrl: './sessions.component.css'
})
export class SessionsComponent implements OnInit {
  private readonly api = inject(SessionsService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly fb = inject(FormBuilder);
  private readonly requests = new Subject<SessionFilters | null>();
  readonly auth = inject(AuthService);
  readonly filters = this.fb.nonNullable.group({
    date: ''
  });
  readonly settings = this.fb.group({
    capacity: this.fb.control<number | null>(null, [Validators.required, Validators.min(1)]),
    durationInMinutes: this.fb.control<number | null>(null, [Validators.required, Validators.min(1)])
  });
  private readonly activities = signal<Activity[]>([]);
  readonly activeActivity = signal<string | null>(null);
  readonly selectedActivity = signal<Activity | null>(null);
  readonly sessions = signal<Session[]>([]);
  readonly loading = signal(false);
  readonly listError = signal('');
  readonly saving = signal(false);
  readonly catalogError = signal('');
  readonly settingsError = signal('');
  readonly notice = signal('');
  private appliedFilters: SessionFilters | null = null;
  private readonly brusselsTime = new Intl.DateTimeFormat('fr-BE', {
    dateStyle: 'long', timeStyle: 'short', timeZone: 'Europe/Brussels'
  });

  constructor() {
    this.requests.pipe(
      switchMap(filters => {
        this.listError.set('');
        this.loading.set(filters !== null);
        if (!filters) return EMPTY;

        return this.api.list(filters).pipe(catchError((error: HttpErrorResponse) => {
          this.listError.set(error.status === 400 && typeof error.error === 'string'
            ? error.error : 'Impossible de charger les séances. Réessayez.');
          this.loading.set(false);
          return EMPTY;
        }));
      }),
      takeUntilDestroyed()
    ).subscribe(sessions => {
      this.sessions.set(sessions);
      this.loading.set(false);
    });
  }

  ngOnInit(): void {
    this.route.queryParamMap.pipe(
      takeUntilDestroyed(this.destroyRef)
    ).subscribe(params => {
      const activity = params.get('activity')?.trim().toLowerCase() || null;
      const date = params.get('date') ?? '';
      this.filters.controls.date.setValue(date);

      if (this.activeActivity() !== activity) {
        this.activeActivity.set(activity);
        this.selectActivitySettings();
      }

      this.appliedFilters = activity ? { activity, date } : null;
      this.requests.next(this.appliedFilters);
    });

    if (this.auth.user()?.roles.includes('Gestionnaire')) {
      this.api.listActivities().pipe(
        takeUntilDestroyed(this.destroyRef)
      ).subscribe({
        next: activities => {
          this.activities.set(activities);
          this.selectActivitySettings();
        },
        error: () => this.catalogError.set('Impossible de charger les paramètres des activités.')
      });
    }
  }

  applyFilters(): void {
    const activity = this.activeActivity();
    if (!activity) return;

    const date = this.filters.controls.date.value;
    if (this.appliedFilters?.date === date) {
      this.requests.next(this.appliedFilters);
      return;
    }

    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { activity, date: date || null }
    });
  }

  saveSettings(): void {
    const activity = this.selectedActivity();
    const { capacity, durationInMinutes } = this.settings.getRawValue();
    if (!activity || capacity === null || durationInMinutes === null || this.settings.invalid || this.saving()) return;

    this.saving.set(true);
    this.settingsError.set('');
    this.notice.set('');
    this.api.updateActivity(activity.code, { capacity, durationInMinutes }).pipe(
      takeUntilDestroyed(this.destroyRef)
    ).subscribe({
      next: updated => {
        this.activities.update(items => items.map(item => item.code === updated.code ? updated : item));
        this.saving.set(false);
        if (this.appliedFilters?.activity === updated.code) {
          this.loadSettings(updated);
          this.notice.set('Paramètres enregistrés.');
          this.requests.next(this.appliedFilters);
        }
      },
      error: (error: HttpErrorResponse) => {
        this.saving.set(false);
        if (this.appliedFilters?.activity !== activity.code) return;
        this.settingsError.set(error.status === 400 && typeof error.error === 'string'
          ? error.error : 'Impossible d’enregistrer les paramètres.');
      }
    });
  }

  formatStart(utc: string): string {
    return this.brusselsTime.format(new Date(utc));
  }

  availablePlaces(session: Session): number {
    return Math.max(0, session.capacity - session.reserved);
  }

  private selectActivitySettings(): void {
    const activity = this.activities().find(item => item.code === this.activeActivity());
    if (activity) this.loadSettings(activity);
    else this.selectedActivity.set(null);
  }

  private loadSettings(activity: Activity): void {
    this.selectedActivity.set(activity);
    this.settings.reset({ capacity: activity.capacity, durationInMinutes: activity.durationInMinutes });
    this.settingsError.set('');
    this.notice.set('');
  }
}
