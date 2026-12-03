import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_URL } from '../config/api-url';

@Injectable({ providedIn: 'root' })
export class HomeApiService {
  private readonly http = inject(HttpClient);

  getHealth(): Observable<{ status: string; message: string; database: string }> {
    return this.http.get<{ status: string; message: string; database: string }>(`${API_URL}/health`);
  }

}
