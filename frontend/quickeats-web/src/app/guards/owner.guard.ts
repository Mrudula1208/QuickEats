import { inject, PLATFORM_ID } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { isPlatformBrowser } from '@angular/common';
import { validateSession } from '../core/utils/jwt.util';

// This guard protects Owner pages.
// Only users with an unexpired JWT carrying the "Owner" role can open them.
export const ownerGuard: CanActivateFn = (_route, state) => {

  const router = inject(Router);
  const platformId = inject(PLATFORM_ID);

  if (!isPlatformBrowser(platformId)) {
    return false;
  }

  const session = validateSession(['Owner']);
  if (session.valid) {
    return true;
  }

  if (session.reason === 'missing' || session.reason === 'expired' || !session.role) {
    router.navigate(['/login'], { queryParams: { returnUrl: state.url } });
    return false;
  }

  // Not an Owner. Go back to Home.
  router.navigate(['/']);
  return false;
};
