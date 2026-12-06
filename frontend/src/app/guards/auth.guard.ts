import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = (route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  if (!auth.accessToken) {
    return router.createUrlTree(['/connexion'], { queryParams: { redirectTo: state.url } });
  }

  const allowedRoles = route.data['roles'] as string[] | undefined;
  if (!allowedRoles?.length) return true;

  const userRoles = auth.user()?.roles ?? [];
  return allowedRoles.some((role) => userRoles.includes(role)) ? true : router.createUrlTree(['/']);
};
