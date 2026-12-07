import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatRadioModule } from '@angular/material/radio';
import { catchError, debounceTime, distinctUntilChanged, map, of, startWith, switchMap } from 'rxjs';
import { ClientSearchResult } from '../../../models/admin.models';
import { AdminService } from '../../../services/admin.service';

export interface AddParticipantDialogData {
  sessionId: number;
  sessionLabel: string;
}

type SearchState =
  | { kind: 'idle' }
  | { kind: 'loading' }
  | { kind: 'ready'; clients: ClientSearchResult[] }
  | { kind: 'error' };

@Component({
  selector: 'app-add-participant-dialog',
  standalone: true,
  imports: [MatDialogModule, MatButtonModule, MatFormFieldModule, MatInputModule, MatRadioModule],
  templateUrl: './add-participant-dialog.component.html'
})
export class AddParticipantDialogComponent {
  readonly data = inject<AddParticipantDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<AddParticipantDialogComponent, boolean>>(MatDialogRef);
  private readonly adminService = inject(AdminService);

  readonly search = signal('');
  readonly selected = signal<ClientSearchResult | null>(null);
  readonly method = signal<'Subscription' | 'Cash'>('Cash');
  readonly amount = signal('');
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  readonly searchState = toSignal(toObservable(this.search).pipe(
    map(term => term.trim()),
    debounceTime(300),
    distinctUntilChanged(),
    switchMap(term => {
      if (term.length < 2) return of<SearchState>({ kind: 'idle' });
      return this.adminService.searchClients(term, this.data.sessionId).pipe(
        map((clients): SearchState => ({ kind: 'ready', clients })),
        catchError(() => of<SearchState>({ kind: 'error' })),
        startWith<SearchState>({ kind: 'loading' })
      );
    })
  ), { initialValue: { kind: 'idle' } as SearchState });

  readonly amountCents = computed(() => {
    const value = Number(this.amount().trim().replace(',', '.'));
    return Number.isFinite(value) && value > 0 ? Math.round(value * 100) : 0;
  });

  readonly canSubmit = computed(() => {
    const client = this.selected();
    if (!client || this.busy()) return false;
    return this.method() === 'Subscription' ? client.subscriptions.length > 0 : this.amountCents() > 0;
  });

  onSearch(event: Event): void {
    this.search.set((event.target as HTMLInputElement).value);
  }

  onAmount(event: Event): void {
    this.amount.set((event.target as HTMLInputElement).value);
  }

  select(client: ClientSearchResult): void {
    this.selected.set(client);
    this.method.set(client.subscriptions.length > 0 ? 'Subscription' : 'Cash');
    this.error.set(null);
  }

  submit(): void {
    const client = this.selected();
    if (!client || !this.canSubmit()) return;

    this.busy.set(true);
    this.error.set(null);
    const cash = this.method() === 'Cash';
    this.adminService.addParticipant(this.data.sessionId, {
      userId: client.userId,
      paymentMethod: this.method(),
      ...(cash ? { amountCents: this.amountCents() } : {})
    }).subscribe({
      next: () => this.dialogRef.close(true),
      error: (error: HttpErrorResponse) => {
        this.busy.set(false);
        const message = (error.error as { message?: string } | null)?.message;
        this.error.set(message ?? "Impossible d'ajouter ce participant.");
      }
    });
  }
}