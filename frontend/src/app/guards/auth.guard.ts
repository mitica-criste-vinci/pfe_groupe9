import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { catchError, map, of } from 'rxjs';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = (route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.accessToken) {
    return router.createUrlTree(['/connexion'], { queryParams: { redirectTo: state.url } });
  }

  const allowedRoles = route.data['roles'] as string[] | undefined;
  if (!allowedRoles?.length) return true;

  const hasRole = (roles: string[]) => allowedRoles.some((role) => roles.includes(role)) ? true : router.createUrlTree(['/']);

  // Après un rafraîchissement, le profil (et donc les rôles) n’est pas encore chargé : on l’attend.
  const user = auth.user();
  if (user) return hasRole(user.roles);
  return auth.getProfile().pipe(
    map((profile) => hasRole(profile.roles)),
    catchError(() => of(router.createUrlTree(['/connexion'], { queryParams: { redirectTo: state.url } })))
  );
};

const isStaffRole = (roles: string[]) => roles.some(role => role === 'Etudiant' || role === 'Gestionnaire');

/**
 * Pages client (mes réservations, mes abonnements, achat, réservation en ligne) : un étudiant ou un
 * gestionnaire n’y a pas accès. Il est renvoyé vers l’outil du personnel correspondant (route data
 * `staffRedirect`, l’inscription d’un client à une séance par défaut) ou vers l’accueil.
 */
export const clientOnlyGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.accessToken) return true;

  const staffTarget = () => {
    const sessionId = route.paramMap.get('id');
    if (route.data['staffRedirect'] === 'session' && sessionId) return router.createUrlTree(['/admin/seances', sessionId]);
    return router.createUrlTree(['/']);
  };
  const decide = (roles: string[]) => isStaffRole(roles) ? staffTarget() : true;

  const user = auth.user();
  if (user) return decide(user.roles);
  return auth.getProfile().pipe(map(profile => decide(profile.roles)), catchError(() => of(true)));
};
