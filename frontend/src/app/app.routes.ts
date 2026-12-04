import { SessionsComponent } from "./pages/sessions/sessions.component";
import { Routes } from '@angular/router';
import { activityPages } from './config/activities';
import { authGuard } from './guards/auth.guard';
import { AccountComponent } from './pages/auth/account/account.component';
import { LoginComponent } from './pages/auth/login/login.component';
import { RegisterComponent } from './pages/auth/register/register.component';

const loadSchedule = () => import('./pages/home/home.component').then(module => module.HomeComponent);

export const routes: Routes = [
  { path: '', loadComponent: loadSchedule, title: 'Kineline — Accueil' },
  ...activityPages.map(activity => ({
    path: `activites/${activity.slug}`,
    loadComponent: loadSchedule,
    data: { activity },
    title: `${activity.name} — Kineline`
  })),
  { path: 'seances/:id', loadComponent: () => import('./pages/session/session.component').then(m => m.SessionComponent), title: 'Séance — Kineline' },
  { path: 'connexion', component: LoginComponent, title: 'Connexion — Kineline' },
  { path: 'inscription', component: RegisterComponent, title: 'Créer un compte — Kineline' },
  { path: 'compte', component: AccountComponent, canActivate: [authGuard], title: 'Mon compte — Kineline' },
  { path: 'sessions', component: SessionsComponent, title: 'Séances — Kineline' },
  { path: '**', redirectTo: '' }
];
