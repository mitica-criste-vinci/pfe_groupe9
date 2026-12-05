import { Routes } from '@angular/router';
import { activityPages } from './config/activities';
import { authGuard } from './guards/auth.guard';
import { AccountComponent } from './pages/auth/account/account.component';
import { LoginComponent } from './pages/auth/login/login.component';
import { RegisterComponent } from './pages/auth/register/register.component';

const loadSchedule = () => import('./pages/schedule/schedule.component').then(module => module.ScheduleComponent);

const loadActivityInformation = () => import('./pages/activity/activity-information.component')
  .then(module => module.ActivityInformationComponent);

function scheduleRoutes(title: string): Routes {
  return [
    { path: '', pathMatch: 'full', loadComponent: loadSchedule, title },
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
  ...activityPages.map(activity => ({
    path: `activites/${activity.slug}`,
    loadComponent: () => import('./pages/activity/activity.component').then(m => m.ActivityComponent),
    children: [
      { path: '', loadComponent: () => import('./pages/activity/activity-landing.component').then(m => m.ActivityLandingComponent), title: `${activity.name} — Kineline` },
      { path: 'calendrier', data: { activity }, children: scheduleRoutes(`Calendrier · ${activity.name} — Kineline`) },
      { path: 'reservation', loadComponent: loadActivityInformation, title: `Réservation · ${activity.name} — Kineline` },
      { path: 'abonnement', loadComponent: loadActivityInformation, title: `Abonnement · ${activity.name} — Kineline` }
    ],
    data: { activity },
    title: `${activity.name} — Kineline`
  })),
  { path: 'seances/:id', redirectTo: 'calendrier/:id', pathMatch: 'full' },
  { path: 'admin', loadComponent: () => import('./pages/admin/admin-home/admin-home.component').then(m => m.AdminHomeComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Administration — Kineline' },
  { path: 'admin/seances', loadComponent: () => import('./pages/admin/admin-sessions/admin-sessions.component').then(m => m.AdminSessionsComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Séances — Kineline' }, 
  { path: 'admin/seances/:id', loadComponent: () => import('./pages/admin/session-participants/session-participants.component').then(m => m.SessionParticipantsComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Participants — Kineline' },
  { path: 'admin/clients', loadComponent: () => import('./pages/admin/admin-clients/admin-clients.component').then(m => m.AdminClientsComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Clients — Kineline' },
  { path: 'admin/clients/:id', loadComponent: () => import('./pages/admin/client-detail/client-detail.component').then(m => m.ClientDetailComponent), canActivate: [authGuard], data: { roles: ['Gestionnaire'] }, title: 'Fiche client — Kineline' },
  { path: 'connexion', component: LoginComponent, title: 'Connexion — Kineline' },
  { path: 'inscription', component: RegisterComponent, title: 'Créer un compte — Kineline' },
  { path: 'compte', component: AccountComponent, canActivate: [authGuard], title: 'Mon compte — Kineline' },
  { path: '**', redirectTo: '' }
];
