import { inject, PLATFORM_ID } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { isPlatformBrowser } from '@angular/common';
import { validateSession } from '../core/utils/jwt.util';

// This guard protects Admin pages.
// Only users with an unexpired JWT carrying the "Admin" role can open them.
export const adminGuard: CanActivateFn = (_route, state) => {

  const router = inject(Router);
  const platformId = inject(PLATFORM_ID);

  if (!isPlatformBrowser(platformId)) {
    return false;
  }

  const session = validateSession(['Admin']);
  if (session.valid) {
    return true;
  }

  if (session.reason === 'missing' || session.reason === 'expired' || !session.role) {
    router.navigate(['/login'], { queryParams: { returnUrl: state.url } });
    return false;
  }

  // Not an Admin. Go back to Home.
  router.navigate(['/']);
  return false;
};
