import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_URL } from '../../../core/api/api-url';
import { Course } from '../models/course.model';

@Injectable({ providedIn: 'root' })
export class HomeApiService {
  private readonly http = inject(HttpClient);

  getHealth(): Observable<{ status: string; message: string; database: string }> {
    return this.http.get<{ status: string; message: string; database: string }>(`${API_URL}/health`);
  }

  getCourses(): Observable<Course[]> {
    return this.http.get<Course[]>(`${API_URL}/courses`);
  }
}
