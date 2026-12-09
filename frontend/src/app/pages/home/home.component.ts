import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, of } from 'rxjs';
import { RouterLink } from '@angular/router';
import { activityPages, withArticle } from '../../config/activities';
import { AuthService } from '../../services/auth.service';
import { BillingService } from '../../services/billing.service';
import { comboAnchor, comboPitch, formatDate, futureDate } from '../../utils/billing-format';
import { Plan } from '../../models/billing.models';

interface NewsItem { key: string; title: string; text: string; link: string[]; fragment?: string; }

@Component({
  imports: [RouterLink],
  templateUrl: './home.component.html',
  styleUrl: './home.component.css'
})
export class HomeComponent {
  readonly activities = activityPages;
  readonly withArticle = withArticle;
  readonly futureDate = futureDate;
  readonly formatDate = formatDate;
  private readonly auth = inject(AuthService);
  /** Un client connecté voit d'abord ses raccourcis (« Mon espace »), un visiteur d'abord les activités. */
  readonly spaceFirst = computed(() => this.auth.user() !== null || !!this.auth.accessToken);

  private readonly plans = toSignal(inject(BillingService).getPlans().pipe(catchError(() => of([] as Plan[]))), { initialValue: [] as Plan[] });

  /** Nouveautés : activités annoncées et nouveaux combinés. */
  readonly news = computed<NewsItem[]>(() => {
    const items: NewsItem[] = activityPages()
      .filter(activity => futureDate(activity.startsOn))
      .map(activity => ({
        key: activity.slug,
        title: `Nouveau : ${activity.name}`,
        text: `${activity.summary} À partir du ${formatDate(activity.startsOn)}, les abonnements sont déjà en prévente.`,
        link: ['/activites', activity.slug]
      }));
    const pairs = new Map<string, Plan[]>();
    for (const plan of this.plans().filter(plan => plan.secondaryActivityId && plan.isNew)) {
      const anchor = comboAnchor(plan.activityId, plan.secondaryActivityId!);
      pairs.set(anchor, [...(pairs.get(anchor) ?? []), plan]);
    }
    for (const [anchor, plans] of pairs) {
      items.push({ key: anchor, title: `Nouveau : le combiné ${plans[0].activityName}`, text: comboPitch(plans), link: ['/abonnements'], fragment: anchor });
    }
    return items;
  });
}
