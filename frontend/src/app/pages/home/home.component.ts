import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, of } from 'rxjs';
import { RouterLink } from '@angular/router';
import { activityPages, withArticle } from '../../config/activities';
import { AuthService } from '../../services/auth.service';
import { BillingService } from '../../services/billing.service';
import { comboAnchor, comboPitch, formatDate, futureDate } from '../../utils/billing-format';
import { Plan } from '../../models/billing.models';

/** Termine une phrase saisie par le gestionnaire, pour pouvoir en ajouter une autre derrière. */
const withPeriod = (text: string) => !text.trim() || /[.!?…]$/.test(text.trim()) ? text.trim() : `${text.trim()}.`;

interface NewsItem { key: string; title: string; text: string; link: string[]; fragment?: string; }
interface StaffTool { icon: string; title: string; text: string; link: string; action: string; }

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
  readonly isStaff = this.auth.isStaff;
  readonly isManager = this.auth.isManager;

  /** Outils du personnel : l'étudiant gère les séances et la caisse, le gestionnaire tout le centre. */
  readonly staffTools = computed<StaffTool[]>(() => {
    const shared: StaffTool[] = [
      { icon: 'event_note', title: 'Séances', text: 'Participants, inscription d’un client, ajout et retrait.', link: '/admin/seances', action: 'Voir les séances' },
      { icon: 'point_of_sale', title: 'Caisse', text: this.isManager() ? 'Encaisser, activer un abonnement, caisse du jour.' : 'Encaisser une formule et activer l’abonnement du client.', link: '/caisse', action: 'Ouvrir la caisse' },
      { icon: 'calendar_month', title: 'Calendrier', text: 'Planning de la semaine et prise des présences.', link: '/calendrier', action: 'Voir le calendrier' }
    ];
    if (!this.isManager()) return shared;
    return [
      ...shared,
      { icon: 'group', title: 'Clients', text: 'Fiches clients, coordonnées et abonnements.', link: '/admin/clients', action: 'Voir les clients' },
      { icon: 'card_membership', title: 'Abonnements clients', text: 'Suivi des abonnements, relances et journal des modifications.', link: '/admin/abonnements', action: 'Suivre les abonnements' },
      { icon: 'pool', title: 'Activités, formules & horaires', text: 'Activités, tarifs, combinés et créneaux de la semaine.', link: '/admin/catalogue', action: 'Gérer le catalogue' },
      { icon: 'medical_information', title: 'Demandes de prolongation', text: 'Certificats médicaux et demandes clients à valider.', link: '/admin/demandes-prolongation', action: 'Examiner les demandes' },
      { icon: 'event_busy', title: 'Fermetures & jours fériés', text: 'Périodes de congé ou de fermeture du centre.', link: '/admin/fermetures', action: 'Gérer les fermetures' },
      { icon: 'monitoring', title: 'Statistiques', text: 'Fréquentation, abonnements, revenus et suivi par client.', link: '/admin/statistiques', action: 'Voir les statistiques' }
    ];
  });

  private readonly plans = toSignal(inject(BillingService).getPlans().pipe(catchError(() => of([] as Plan[]))), { initialValue: [] as Plan[] });

  /** Nouveautés : activités annoncées et nouveaux combinés. */
  readonly news = computed<NewsItem[]>(() => {
    const items: NewsItem[] = activityPages()
      .filter(activity => futureDate(activity.startsOn))
      .map(activity => ({
        key: activity.slug,
        title: `Nouveau : ${activity.name}`,
        text: `${withPeriod(activity.summary)} À partir du ${formatDate(activity.startsOn)}, les abonnements sont déjà en prévente.`,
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

  /** Nouveautés encore affichées : celles fermées par la croix reviennent à la prochaine connexion. */
  readonly visibleNews = computed(() => this.news().filter(item => !this.auth.dismissedNews().has(item.key)));

  dismissNews(key: string): void {
    this.auth.dismissNews(key);
  }
}
