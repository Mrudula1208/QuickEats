import { inject, PLATFORM_ID } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { isPlatformBrowser } from '@angular/common';
import { validateSession } from '../core/utils/jwt.util';

// Protects customer-only pages: validates JWT expiry and JWT role claim.
export const customerGuard: CanActivateFn = (_route, state) => {
  const router = inject(Router);
  const platformId = inject(PLATFORM_ID);

  if (!isPlatformBrowser(platformId)) {
    return false;
  }

  const session = validateSession(['Customer']);
  if (session.valid) {
    return true;
  }

  if (session.reason === 'missing' || session.reason === 'expired' || !session.role) {
    router.navigate(['/login'], { queryParams: { returnUrl: state.url } });
    return false;
  }

  if (session.role === 'Owner') {
    router.navigate(['/owner']);
  } else if (session.role === 'Admin') {
    router.navigate(['/admin/dashboard']);
  } else if (session.role === 'DeliveryPartner' || session.role === 'Delivery Partner') {
    router.navigate(['/delivery/dashboard']);
  } else {
    router.navigate(['/']);
  }

  return false;
};
