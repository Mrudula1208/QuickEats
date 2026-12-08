import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';

import { AuthService } from './auth.service';
import { ProfileService } from './profile.service';
import { CheckoutDataService } from './checkout-data.service';
import { isSafeReturnUrl } from '../utils/jwt.util';
import { environment } from '../../../environments/environment';

describe('AuthService', () => {
  let service: AuthService;
  let profileService: ProfileService;
  let checkoutData: CheckoutDataService;
  let httpMock: HttpTestingController;
  let router: Router;

  const makeJwt = (role: string, expOffsetSec: number, userId: number | string = 42): string => {
    const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
    const payload = btoa(
      JSON.stringify({
        'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier': String(userId),
        'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': role,
        exp: Math.floor(Date.now() / 1000) + expOffsetSec
      })
    );
    return `${header}.${payload}.sig`;
  };

  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])]
    });
    service = TestBed.inject(AuthService);
    profileService = TestBed.inject(ProfileService);
    checkoutData = TestBed.inject(CheckoutDataService);
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
    sessionStorage.clear();
  });

  it('calls login and register API endpoints with expected payloads', () => {
    let regMsg = '';
    service.register({
      name: 'Cust',
      email: 'cust@test.com',
      phoneNumber: '9876543210',
      password: 'Password@1',
      role: 'Customer'
    }).subscribe(res => (regMsg = res.message));

    const regReq = httpMock.expectOne(`${environment.apiUrl}/Auth/register`);
    expect(regReq.request.method).toBe('POST');
    expect(regReq.request.body.email).toBe('cust@test.com');
    regReq.flush({ message: 'Registered', pendingApproval: false });
    expect(regMsg).toBe('Registered');

    let loginRole = '';
    service.login({ email: 'cust@test.com', password: 'Password@1' }).subscribe(res => (loginRole = res.role));
    const loginReq = httpMock.expectOne(`${environment.apiUrl}/Auth/login`);
    expect(loginReq.request.method).toBe('POST');
    loginReq.flush({ id: 42, token: makeJwt('Customer', 3600), name: 'Cust', email: 'cust@test.com', role: 'Customer', profileImageUrl: '' });
    expect(loginRole).toBe('Customer');
  });

  it('sets session, extracts userId cleanly, and clears all auth/profile/checkout state on logout', () => {
    const token = makeJwt('Customer', 3600, 42);
    service.setSession({
      id: 42,
      token,
      name: 'Alice',
      email: 'alice@test.com',
      role: 'Customer',
      profileImageUrl: '/uploads/profile/a.png'
    });
    localStorage.setItem('phoneNumber', '9876543210');
    profileService.loadFromStorage();
    checkoutData.setPendingOrderId(101);

    expect(service.isLoggedIn()).toBe(true);
    expect(service.getRole()).toBe('Customer');
    expect(service.getUserId()).toBe(42);
    expect(profileService.getProfile().fullName).toBe('Alice');

    service.logout();

    expect(service.isLoggedIn()).toBe(false);
    expect(service.getToken()).toBeNull();
    expect(service.getUserId()).toBeNull();
    expect(localStorage.getItem('phoneNumber')).toBeNull();
    expect(sessionStorage.getItem('quickeats_pending_payment_order_id')).toBeNull();
    expect(profileService.getProfile().fullName).toBe('');
    expect(checkoutData.getPendingOrderId()).toBeNull();
  });

  it('handles unauthorized sessions by clearing storage, preserving safe returnUrl, and rejecting expired tokens', () => {
    localStorage.setItem('token', makeJwt('Customer', -60, 42));
    expect(service.isLoggedIn()).toBe(false);
    expect(localStorage.getItem('token')).toBeNull();

    const navCalls: unknown[] = [];
    router.navigate = ((commands: unknown[], extras?: unknown) => {
      navCalls.push({ commands, extras });
      return Promise.resolve(true);
    }) as typeof router.navigate;

    expect(service.handleUnauthorized('/orders')).toBe(true);
    expect(service.handleUnauthorized('/cart')).toBe(false); // Deduplicated while redirect promise pending
    expect(navCalls.length).toBe(1);
    expect(navCalls[0]).toEqual({ commands: ['/login'], extras: { queryParams: { returnUrl: '/orders' } } });
  });

  it('validates return URLs safely against open redirects and backslashes', () => {
    expect(isSafeReturnUrl('/checkout')).toBe(true);
    expect(isSafeReturnUrl('/orders?tab=recent')).toBe(true);
    expect(isSafeReturnUrl('//evil.com')).toBe(false);
    expect(isSafeReturnUrl('/\\evil.com')).toBe(false);
    expect(isSafeReturnUrl('https://evil.com/checkout')).toBe(false);
    expect(isSafeReturnUrl('javascript:alert(1)')).toBe(false);
    expect(isSafeReturnUrl('/login')).toBe(false);
    expect(isSafeReturnUrl('/register')).toBe(false);
  });
});
