import { inject, PLATFORM_ID } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { isPlatformBrowser } from '@angular/common';
import { validateSession } from '../core/utils/jwt.util';

export const authGuard: CanActivateFn = (_route, state) => {

  const router = inject(Router);
  const platformId = inject(PLATFORM_ID);

  if (!isPlatformBrowser(platformId)) {
    return false;
  }

  const session = validateSession();
  if (session.valid) {
    return true;
  }

  // Remember where the user wanted to go so we can return after login.
  router.navigate(['/login'], { queryParams: { returnUrl: state.url } });
  return false;
};

