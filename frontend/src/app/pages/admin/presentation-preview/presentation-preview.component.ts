import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink, RouterOutlet } from '@angular/router';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ActivitiesService } from '../../../services/activities.service';
import { ManageService } from '../../../services/manage.service';
import { apiError } from '../../../utils/billing-format';
import { PresentationPreview } from './presentation-preview.resolver';

/**
 * Aperçu de la page de présentation, visible seulement par le gestionnaire : le brouillon
 * (ou la page d'une activité encore fermée) s'affiche comme les clients le verront.
 */
@Component({
  imports: [RouterLink, RouterOutlet],
  templateUrl: './presentation-preview.component.html',
  styleUrls: ['../../activity/activity.component.css', './presentation-preview.component.css']
})
export class PresentationPreviewComponent {
  private readonly manage = inject(ManageService);
  private readonly activities = inject(ActivitiesService);
  private readonly router = inject(Router);
  private readonly snack = inject(MatSnackBar);

  readonly preview = inject(ActivatedRoute).snapshot.data['preview'] as PresentationPreview;
  readonly activity = this.preview.page;
  readonly publishing = signal(false);

  publish(): void {
    if (this.preview.isActive
        && !confirm(`Publier ce brouillon ? Il remplacera tout de suite la page de ${this.activity.name} vue par les clients.`)) return;
    this.publishing.set(true);
    this.manage.publishPresentation(this.preview.activityId).subscribe({
      next: () => {
        void this.activities.loadCatalog();
        this.snack.open(this.preview.isActive ? 'Page publiée : les clients la voient maintenant.' : 'Page publiée : elle sera visible à l’ouverture de l’activité.', 'OK', { duration: 6000 });
        void this.router.navigateByUrl('/admin/catalogue');
      },
      error: error => {
        this.publishing.set(false);
        this.snack.open(apiError(error), 'OK', { duration: 7000 });
      }
    });
  }
}
