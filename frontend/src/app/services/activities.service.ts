import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_URL } from '../config/api-url';
import { ActivityPage, activityPages, presentationOf } from '../config/activities';
import { ActivityDto, ActivityFullDto } from '../models/activity.model';

/** Ordre historique du centre ; les nouvelles activités suivent, par ordre de création. */
const preferredOrder = ['aquabike', 'aquapower', 'aquagym'];

@Injectable({ providedIn: 'root' })
export class ActivitiesService {
  private readonly http = inject(HttpClient);

  getById(activityId: number) {
    return this.http.get<ActivityFullDto>(`${API_URL}/activities/${activityId}`);
  }

  /** Charge (ou recharge) la liste des activités actives partagée par toute l'application. */
  async loadCatalog(): Promise<void> {
    try {
      const activities = await firstValueFrom(this.http.get<ActivityDto[]>(`${API_URL}/activities`));
      const rank = (activity: ActivityDto) => {
        const index = preferredOrder.indexOf(activity.slug);
        return index === -1 ? preferredOrder.length + activity.id : index;
      };
      activityPages.set(activities
        .filter(activity => activity.isActive)
        .sort((a, b) => rank(a) - rank(b))
        .map((activity): ActivityPage => ({
          id: activity.id,
          name: activity.name,
          slug: activity.slug,
          summary: activity.summary,
          description: activity.description,
          startsOn: activity.startsOn ?? null,
          presentation: activity.presentation ?? presentationOf(activity)
        })));
    } catch {
      // API injoignable : l'application démarre quand même, les pages affichent leurs propres erreurs.
    }
  }
}
