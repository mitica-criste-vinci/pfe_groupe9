import { Component, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { catchError, debounceTime, distinctUntilChanged, map, of, startWith, switchMap } from 'rxjs';
import { ClientSummary } from '../../../models/admin.models';
import { AdminService } from '../../../services/admin.service';

type SearchState =
  | { kind: 'idle' }
  | { kind: 'loading' }
  | { kind: 'ready'; clients: ClientSummary[] }
  | { kind: 'error' };

@Component({
  selector: 'app-admin-clients',
  standalone: true,
  imports: [RouterLink, MatButtonModule, MatCardModule, MatFormFieldModule, MatInputModule],
  templateUrl: './admin-clients.component.html',
  styleUrl: './admin-clients.component.css'
})
export class AdminClientsComponent {
  private readonly adminService = inject(AdminService);
  readonly search = signal('');

  readonly state = toSignal(toObservable(this.search).pipe(
    map(term => term.trim()),
    debounceTime(300),
    distinctUntilChanged(),
    switchMap(term => {
      if (term.length === 1) return of<SearchState>({ kind: 'idle' });
      return this.adminService.lookupClients(term).pipe(
        map((clients): SearchState => ({ kind: 'ready', clients })),
        catchError(() => of<SearchState>({ kind: 'error' })),
        startWith<SearchState>({ kind: 'loading' })
      );
    })
  ), { initialValue: { kind: 'loading' } as SearchState });

  onSearch(event: Event): void {
    this.search.set((event.target as HTMLInputElement).value);
  }
}