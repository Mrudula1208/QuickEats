import { inject, PLATFORM_ID } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { isPlatformBrowser } from '@angular/common';
import { validateSession } from '../core/utils/jwt.util';

// This guard protects Delivery Partner pages.
// Only users with an unexpired JWT carrying the "DeliveryPartner" role can open them.
export const deliveryPartnerGuard: CanActivateFn = (_route, state) => {

  const router = inject(Router);
  const platformId = inject(PLATFORM_ID);

  if (!isPlatformBrowser(platformId)) {
    return false;
  }

  const session = validateSession(['DeliveryPartner', 'Delivery Partner']);
  if (session.valid) {
    return true;
  }

  if (session.reason === 'missing' || session.reason === 'expired' || !session.role) {
    router.navigate(['/login'], { queryParams: { returnUrl: state.url } });
    return false;
  }

  // Not a Delivery Partner. Go back to Home.
  router.navigate(['/']);
  return false;
};
