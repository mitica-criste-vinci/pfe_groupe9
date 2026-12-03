import { SessionsComponent } from "./pages/sessions/sessions.component";
import { Routes } from '@angular/router';
import { authGuard } from './guards/auth.guard';
import { AccountComponent } from './pages/auth/account/account.component';
import { LoginComponent } from './pages/auth/login/login.component';
import { RegisterComponent } from './pages/auth/register/register.component';
import { HomeComponent } from './pages/home/home.component';

export const routes: Routes = [
  { path: '', component: HomeComponent, title: 'Kineline — Accueil' },
  { path: 'connexion', component: LoginComponent, title: 'Connexion — Kineline' },
  { path: 'inscription', component: RegisterComponent, title: 'Créer un compte — Kineline' },
  { path: 'compte', component: AccountComponent, canActivate: [authGuard], title: 'Mon compte — Kineline' },
  { path: 'sessions', component: SessionsComponent, title: 'Séances — Kineline' },
  { path: '**', redirectTo: '' }
];
