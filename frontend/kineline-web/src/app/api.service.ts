import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Course } from './course.model';

const API_URL = 'http://localhost:5080/api';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  getHealth(): Observable<{ status: string; message: string; database: string }> {
    return this.http.get<{ status: string; message: string; database: string }>(`${API_URL}/health`);
  }

  getCourses(): Observable<Course[]> {
    return this.http.get<Course[]>(`${API_URL}/courses`);
  }
}
