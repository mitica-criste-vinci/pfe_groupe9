import { Component, OnInit, inject, signal } from '@angular/core';
import { ApiService } from './api.service';
import { Course } from './course.model';

@Component({
  selector: 'app-root',
  standalone: true,
  templateUrl: './app.component.html'
})
export class AppComponent implements OnInit {
  private readonly api = inject(ApiService);
  readonly status = signal('Connexion à l’API…');
  readonly courses = signal<Course[]>([]);
  readonly error = signal('');

  ngOnInit(): void {
    this.api.getHealth().subscribe({
      next: (health) => this.status.set(`${health.message} Base de données ${health.database}.`),
      error: () => {
        this.status.set('');
        this.error.set('Impossible de joindre l’API. Vérifiez qu’elle est démarrée sur le port 5080.');
      }
    });

    this.api.getCourses().subscribe({
      next: (courses) => this.courses.set(courses),
      error: () => this.error.set('Les séances n’ont pas pu être chargées.')
    });
  }
}
