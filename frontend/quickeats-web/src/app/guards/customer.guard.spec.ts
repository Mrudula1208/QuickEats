import { PLATFORM_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot } from '@angular/router';
import { customerGuard } from './customer.guard';

function makeJwt(payload: Record<string, unknown>): string {
  const encode = (obj: Record<string, unknown>) =>
    btoa(JSON.stringify(obj)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
  return `${encode({ alg: 'HS256', typ: 'JWT' })}.${encode(payload)}.signature`;
}

describe('customerGuard', () => {
  let navigateCalls: unknown[][];

  const runGuard = (url = '/cart') =>
    TestBed.runInInjectionContext(() =>
      customerGuard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot)
    );

  beforeEach(() => {
    navigateCalls = [];
    localStorage.clear();

    TestBed.configureTestingModule({
      providers: [
        { provide: PLATFORM_ID, useValue: 'browser' },
        {
          provide: Router,
          useValue: {
            navigate: (...args: unknown[]) => {
              navigateCalls.push(args);
              return Promise.resolve(true);
            }
          }
        }
      ]
    });
  });

  afterEach(() => {
    localStorage.clear();
  });

  it('rejects an expired JWT, clears auth storage, and redirects to login', () => {
    const expiredToken = makeJwt({
      exp: Math.floor(Date.now() / 1000) - 60,
      'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'Customer'
    });
    localStorage.setItem('token', expiredToken);
    localStorage.setItem('role', 'Customer');

    const allowed = runGuard('/checkout');

    expect(allowed).toBe(false);
    expect(localStorage.getItem('token')).toBeNull();
    expect(localStorage.getItem('role')).toBeNull();
    expect(navigateCalls).toEqual([[['/login'], { queryParams: { returnUrl: '/checkout' } }]]);
  });

  it('ignores spoofed localStorage role when JWT role claim is Owner', () => {
    const ownerToken = makeJwt({
      exp: Math.floor(Date.now() / 1000) + 3600,
      'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'Owner'
    });
    localStorage.setItem('token', ownerToken);
    localStorage.setItem('role', 'Customer');

    const allowed = runGuard('/cart');

    expect(allowed).toBe(false);
    expect(navigateCalls).toEqual([[['/owner']]]);
  });

  it('allows access for a valid unexpired Customer JWT', () => {
    const customerToken = makeJwt({
      exp: Math.floor(Date.now() / 1000) + 3600,
      'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'Customer'
    });
    localStorage.setItem('token', customerToken);

    const allowed = runGuard('/cart');

    expect(allowed).toBe(true);
    expect(navigateCalls.length).toBe(0);
  });
});
