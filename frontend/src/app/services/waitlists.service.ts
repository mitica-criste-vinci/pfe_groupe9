import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import { WaitlistEntry } from '../models/waitlist-entry.model';

@Injectable({ providedIn: 'root' })
export class WaitlistsService {
  private readonly http = inject(HttpClient);
  private readonly url = API_URL + '/waitlists';

  mine() {
    return this.http.get<WaitlistEntry[]>(this.url + '/mine');
  }

  join(request: Pick<WaitlistEntry, 'sessionId' | 'partySize' | 'paymentMethod'>) {
    return this.http.post<void>(this.url, request);
  }

  cancel(id: number) {
    return this.http.delete<void>(this.url + '/' + id);
  }

  restore(id: number) {
    return this.http.post<void>(this.url + '/' + id + '/restore', {});
  }
}
