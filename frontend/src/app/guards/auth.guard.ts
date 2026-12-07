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
