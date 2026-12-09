import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../config/api-url';
import { ClosurePeriod } from '../models/closure-period.models';

@Injectable({ providedIn: 'root' })
export class ClosurePeriodsService {
  private readonly http = inject(HttpClient);

  listForYear(year: number) {
    return this.http.get<ClosurePeriod[]>(`${API_URL}/closure-periods`, {
      params: { year }
    });
  }
}
