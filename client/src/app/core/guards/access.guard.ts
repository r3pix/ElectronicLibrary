import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';

// The library: open to guests when the API allows them, otherwise only to accounts with Reader or Admin.
export const libraryGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (authService.canBrowse()) return true;
  return router.createUrlTree([authService.isAuthenticated() ? '/no-access' : '/login']);
};

export const adminGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  return authService.isAdmin() ? true : router.createUrlTree(['/']);
};
