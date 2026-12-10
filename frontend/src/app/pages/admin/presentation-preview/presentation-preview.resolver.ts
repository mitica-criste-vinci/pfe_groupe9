import { inject } from '@angular/core';
import { RedirectCommand, ResolveFn, Router } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { ActivityPage, presentationOf } from '../../../config/activities';
import { ManageService } from '../../../services/manage.service';

/** Aperçu d'une page de présentation, réservé au gestionnaire. */
export interface PresentationPreview {
  /** Page affichée : le brouillon s'il existe, sinon la page publiée (ou par défaut). */
  page: ActivityPage;
  activityId: number;
  isDraft: boolean;
  /** Activité ouverte : sa page publiée est visible par les clients. */
  isActive: boolean;
}

/** Charge l'activité depuis le catalogue du gestionnaire : fonctionne aussi pour une activité fermée. */
export const presentationPreviewResolver: ResolveFn<PresentationPreview | RedirectCommand> = route => {
  const router = inject(Router);
  const back = new RedirectCommand(router.parseUrl('/admin/catalogue'));
  const id = Number(route.paramMap.get('id'));
  return inject(ManageService).getCatalog().pipe(
    map(catalog => {
      const activity = catalog.find(item => item.id === id);
      if (!activity) return back;
      return {
        activityId: activity.id,
        isDraft: !!activity.presentationDraft,
        isActive: activity.isActive,
        page: {
          id: activity.id,
          name: activity.name,
          slug: activity.slug,
          summary: activity.summary,
          description: activity.description,
          startsOn: activity.startsOn ?? null,
          presentation: activity.presentationDraft ?? activity.presentation ?? presentationOf(activity)
        }
      };
    }),
    catchError(() => of(back))
  );
};
