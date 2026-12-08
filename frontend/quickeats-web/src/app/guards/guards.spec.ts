import { PLATFORM_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, provideRouter } from '@angular/router';

import { authGuard } from './auth.guard';
import { adminGuard } from './admin.guard';
import { ownerGuard } from './owner.guard';
import { deliveryPartnerGuard } from './delivery-partner.guard';

describe('Role & Auth Route Guards', () => {
  const makeJwt = (claims: Record<string, unknown>): string => {
    const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
    const payload = btoa(JSON.stringify(claims));
    return `${header}.${payload}.sig`;
  };

  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    localStorage.clear();
  });

  it('protects authGuard, adminGuard, ownerGuard, and deliveryPartnerGuard by JWT claims', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const router = TestBed.inject(Router);
    const navHistory: string[] = [];
    router.navigate = ((commands: any[]) => {
      navHistory.push(commands[0]);
      return Promise.resolve(true);
    }) as typeof router.navigate;

    const route = {} as ActivatedRouteSnapshot;
    const state = { url: '/admin/dashboard' } as RouterStateSnapshot;

    // Missing token -> redirect to /login
    expect(TestBed.runInInjectionContext(() => authGuard(route, state))).toBe(false);
    expect(navHistory.at(-1)).toBe('/login');

    // Spoofed localStorage role is ignored when JWT says Customer
    localStorage.setItem('token', makeJwt({
      'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'Customer',
      exp: Math.floor(Date.now() / 1000) + 3600
    }));
    localStorage.setItem('role', 'Admin');

    expect(TestBed.runInInjectionContext(() => adminGuard(route, state))).toBe(false);
    expect(navHistory.at(-1)).toBe('/');
    expect(TestBed.runInInjectionContext(() => ownerGuard(route, state))).toBe(false);
    expect(TestBed.runInInjectionContext(() => deliveryPartnerGuard(route, state))).toBe(false);
    expect(TestBed.runInInjectionContext(() => authGuard(route, state))).toBe(true);

    // Valid role tokens pass matching guards
    localStorage.setItem('token', makeJwt({ role: 'Admin', exp: Math.floor(Date.now() / 1000) + 3600 }));
    expect(TestBed.runInInjectionContext(() => adminGuard(route, state))).toBe(true);

    localStorage.setItem('token', makeJwt({ role: 'Owner', exp: Math.floor(Date.now() / 1000) + 3600 }));
    expect(TestBed.runInInjectionContext(() => ownerGuard(route, state))).toBe(true);

    localStorage.setItem('token', makeJwt({ role: 'DeliveryPartner', exp: Math.floor(Date.now() / 1000) + 3600 }));
    expect(TestBed.runInInjectionContext(() => deliveryPartnerGuard(route, state))).toBe(true);

    // Expired token clears storage and redirects to /login
    localStorage.setItem('token', makeJwt({ role: 'Admin', exp: Math.floor(Date.now() / 1000) - 60 }));
    expect(TestBed.runInInjectionContext(() => adminGuard(route, state))).toBe(false);
    expect(localStorage.getItem('token')).toBeNull();
    expect(navHistory.at(-1)).toBe('/login');
  });

  it('fails closed during non-browser (server) execution', () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: PLATFORM_ID, useValue: 'server' }]
    });

    const route = {} as ActivatedRouteSnapshot;
    const state = { url: '/admin/dashboard' } as RouterStateSnapshot;

    expect(TestBed.runInInjectionContext(() => authGuard(route, state))).toBe(false);
    expect(TestBed.runInInjectionContext(() => adminGuard(route, state))).toBe(false);
    expect(TestBed.runInInjectionContext(() => ownerGuard(route, state))).toBe(false);
    expect(TestBed.runInInjectionContext(() => deliveryPartnerGuard(route, state))).toBe(false);
  });
});
