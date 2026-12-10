import { ActivatedRouteSnapshot, BaseRouteReuseStrategy, CanMatchFn, ResolveFn, Router, Routes } from '@angular/router';
import { inject } from '@angular/core';
import { ActivityPage, activityBySlug } from './config/activities';
import { authGuard, clientOnlyGuard } from './guards/auth.guard';
import { presentationPreviewResolver } from './pages/admin/presentation-preview/presentation-preview.resolver';
import { AccountComponent } from './pages/auth/account/account.component';
import { LoginComponent } from './pages/auth/login/login.component';
import { RegisterComponent } from './pages/auth/register/register.component';

const loadSchedule = () => import('./pages/schedule/schedule.component').then(module => module.ScheduleComponent);

const loadMyReservations = () => import('./pages/my-reservations/my-reservations.component')
  .then(module => module.MyReservationsComponent);

/** Slug de l’activité, lu sur la route /activites/:slug ou l’une de ses routes parentes. */
function slugOf(route: ActivatedRouteSnapshot): string | null {
  return route.pathFromRoot.map(item => item.paramMap.get('slug')).filter(Boolean).at(-1) ?? null;
}

/** Les activités viennent de la base : seules celles qui existent ouvrent une page, les autres renvoient à l’accueil. */
const knownActivity: CanMatchFn = (_route, segments) => !!activityBySlug(segments[1]?.path);
const activityResolver: ResolveFn<ActivityPage> = route => activityBySlug(slugOf(route))!;
const activityTitle = (prefix: string): ResolveFn<string> =>
  route => `${prefix}${activityBySlug(slugOf(route))?.name ?? 'Activité'} — Kineline`;

/**
 * Toutes les activités partagent la route /activites/:slug : quand on passe de l’une à l’autre,
 * la page est recréée pour afficher la bonne activité (Angular réutiliserait sinon l’ancienne).
 */
export class ActivityRouteReuseStrategy extends BaseRouteReuseStrategy {
  override shouldReuseRoute(future: ActivatedRouteSnapshot, current: ActivatedRouteSnapshot): boolean {
    return future.routeConfig === current.routeConfig
      && (future.routeConfig?.path !== 'activites/:slug' || future.params['slug'] === current.params['slug']);
  }
}

function scheduleRoutes(title: string | ResolveFn<string>): Routes {
  return [
    { path: '', pathMatch: 'full', loadComponent: loadSchedule, title },
    {
      path: ':id/reserver',
      canActivate: [clientOnlyGuard],
      data: { staffRedirect: 'session' },
      loadComponent: () => import('./pages/reservation/reservation.component').then(m => m.ReservationComponent),
      title: 'Réserver une séance — Kineline'
    },
    {
      path: ':id',
      loadComponent: () => import('./pages/session/session.component').then(m => m.SessionComponent),
      title: 'Séance — Kineline'
    }
  ];
}

export const routes: Routes = [
  { path: '', pathMatch: 'full', loadComponent: () => import('./pages/home/home.component').then(m => m.HomeComponent), title: 'Kineline — Accueil' },
  { path: 'calendrier', children: scheduleRoutes('Calendrier des séances — Kineline') },
  // Ancienne page d’abonnement par activité : toutes les formules sont maintenant sur /abonnements.
  { path: 'activites/:slug/abonnement', redirectTo: ({ params }) => inject(Router).createUrlTree(['/abonnements'], { fragment: params['slug'] }) },
  {
    path: 'activites/:slug',
    canMatch: [knownActivity],
    resolve: { activity: activityResolver },
    loadComponent: () => import('./pages/activity/activity.component').then(m => m.ActivityComponent),
    children: [
      { path: '', loadComponent: () => import('./pages/activity/activity-landing.component').then(m => m.ActivityLandingComponent), title: activityTitle('') },
      { path: 'calendrier', resolve: { activity: activityResolver }, children: scheduleRoutes(activityTitle('Calendrier · ')) },
      { path: 'reservation', canActivate: [clientOnlyGuard], loadComponent: loadMyReservations, title: activityTitle('Réservation · ') }
    ]
  },
  { path: 'compte/reservations', canActivate: [clientOnlyGuard], loadComponent: loadMyReservations, title: 'Mes réservations — Kineline' },
  { path: 'abonnements', canActivate: [clientOnlyGuard], loadComponent: () => import('./pages/billing/plans/plans.component').then(m => m.PlansComponent), title: 'Abonnements — Kineline' },
  { path: 'seances/:id', redirectTo: 'calendrier/:id', pathMatch: 'full' },
  // Les raccourcis d’administration sont sur la page d’accueil du personnel.
  { path: 'admin', pathMatch: 'full', redirectTo: '' },
  { path: 'admin/statistiques', loadComponent: () => import('./pages/admin/statistics/admin-statistics.component').then(m => m.AdminStatisticsComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Statistiques — Kineline' },
  { path: 'admin/seances', loadComponent: () => import('./pages/admin/admin-sessions/admin-sessions.component').then(m => m.AdminSessionsComponent), canActivate: [authGuard], data: { roles: ['Etudiant', 'Gestionnaire'] }, title: 'Séances — Kineline' }, 
  { path: 'admin/seances/:id', loadComponent: () => import('./pages/admin/session-participants/session-participants.component').then(m => m.SessionParticipantsComponent), canActivate: [authGuard], data: { roles: ['Etudiant', 'Gestionnaire'] }, title: 'Participants — Kineline' },
  { path: 'admin/demandes-prolongation', loadComponent: () => import('./pages/admin/extension-requests/extension-requests.component').then(m => m.ExtensionRequestsComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Demandes de prolongation — Kineline' },
  { path: 'admin/fermetures', loadComponent: () => import('./pages/admin/closure-periods/closure-periods.component').then(m => m.ClosurePeriodsComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Fermetures — Kineline' },
  { path: 'etudiant/presences/:sessionId', loadComponent: () => import('./pages/attendance/attendance.component').then(m => m.AttendanceComponent), canActivate: [authGuard], data: { roles: ['Etudiant'] }, title: 'Prise des présences — Kineline' },
  { path: 'admin/clients', loadComponent: () => import('./pages/admin/admin-clients/admin-clients.component').then(m => m.AdminClientsComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Clients — Kineline' },
  { path: 'admin/clients/:id', loadComponent: () => import('./pages/admin/client-detail/client-detail.component').then(m => m.ClientDetailComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Fiche client — Kineline' },
  { path: 'admin/abonnements', loadComponent: () => import('./pages/admin/subscriptions-admin/subscriptions-admin.component').then(m => m.SubscriptionsAdminComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Abonnements clients — Kineline' },
  { path: 'admin/catalogue', loadComponent: () => import('./pages/admin/subscriptions-admin/subscriptions-admin.component').then(m => m.SubscriptionsAdminComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'], section: 'catalog' }, title: 'Activités, formules & horaires — Kineline' },
  {
    path: 'admin/catalogue/apercu/:id',
    canActivate: [authGuard], data: { roles: ['Gestionnaire'] },
    resolve: { preview: presentationPreviewResolver },
    loadComponent: () => import('./pages/admin/presentation-preview/presentation-preview.component').then(m => m.PresentationPreviewComponent),
    title: 'Aperçu de la page — Kineline',
    children: [{ path: '', loadComponent: () => import('./pages/activity/activity-landing.component').then(m => m.ActivityLandingComponent) }]
  },
  { path: 'connexion', component: LoginComponent, title: 'Connexion — Kineline' },
  { path: 'inscription', component: RegisterComponent, title: 'Créer un compte — Kineline' },
  { path: 'compte', component: AccountComponent, canActivate: [authGuard], title: 'Mon compte — Kineline' },
  { path: 'compte/abonnements', loadComponent: () => import('./pages/billing/my-subscriptions/my-subscriptions.component').then(m => m.MySubscriptionsComponent), canActivate: [authGuard, clientOnlyGuard], title: 'Mes abonnements — Kineline' },
  { path: 'paiement/:sessionId', loadComponent: () => import('./pages/billing/checkout/checkout.component').then(m => m.CheckoutComponent), title: 'Paiement sécurisé — Kineline' },
  { path: 'caisse', loadComponent: () => import('./pages/desk/desk.component').then(m => m.DeskComponent), canActivate: [authGuard], data: { roles: ['Etudiant', 'Gestionnaire'] }, title: 'Caisse — Kineline' },
  { path: '**', redirectTo: '' }
];
