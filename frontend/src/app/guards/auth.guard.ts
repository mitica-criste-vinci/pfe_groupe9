import { CanActivateFn, Router } from '@angular/router';
import { inject } from '@angular/core';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(AuthService);
  if (auth.accessToken) return true;

  return inject(Router).createUrlTree(['/connexion'], { queryParams: { redirectTo: state.url } });
};
