import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';
import { AccountComponent } from './features/auth/pages/account/account.component';
import { LoginComponent } from './features/auth/pages/login/login.component';
import { RegisterComponent } from './features/auth/pages/register/register.component';
import { HomeComponent } from './features/home/pages/home.component';

export const routes: Routes = [
  { path: '', component: HomeComponent, title: 'Kineline — Accueil' },
  { path: 'connexion', component: LoginComponent, title: 'Connexion — Kineline' },
  { path: 'inscription', component: RegisterComponent, title: 'Créer un compte — Kineline' },
  { path: 'compte', component: AccountComponent, canActivate: [authGuard], title: 'Mon compte — Kineline' },
  { path: '**', redirectTo: '' }
];
