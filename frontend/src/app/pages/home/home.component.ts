import { Component, OnInit, inject, signal } from '@angular/core';
import { HomeApiService } from '../../services/home-api.service';
import { Course } from '../../models/course.model';

@Component({
  standalone: true,
  templateUrl: './home.component.html',
  styleUrl: './home.component.css'
})
export class HomeComponent implements OnInit {
  private readonly api = inject(HomeApiService);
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
