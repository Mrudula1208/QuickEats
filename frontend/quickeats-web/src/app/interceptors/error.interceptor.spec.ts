import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { errorInterceptor } from './error.interceptor';
import { environment } from '../../environments/environment';
import { ProfileService } from '../core/services/profile.service';
import { CheckoutDataService } from '../core/services/checkout-data.service';

describe('errorInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let router: Router;
  let profileService: ProfileService;
  let checkoutData: CheckoutDataService;

  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    });

    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    profileService = TestBed.inject(ProfileService);
    checkoutData = TestBed.inject(CheckoutDataService);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
    sessionStorage.clear();
  });

  it('clears auth, profile, and pending order session on 401 and deduplicates concurrent redirects', () => {
    localStorage.setItem('token', 'expired-token');
    localStorage.setItem('userId', '7');
    localStorage.setItem('role', 'Customer');
    localStorage.setItem('phoneNumber', '9876543210');
    checkoutData.setPendingOrderId(88);
    profileService.loadFromStorage();

    const navCalls: unknown[] = [];
    const originalNavigate = router.navigate.bind(router);
    router.navigate = ((commands: any[], extras?: any) => {
      navCalls.push({ commands, extras });
      return Promise.resolve(true);
    }) as typeof router.navigate;

    try {
      http.get(`${environment.apiUrl}/Order`).subscribe({ error: () => {} });
      http.get(`${environment.apiUrl}/Favorite`).subscribe({ error: () => {} });

      const req1 = httpMock.expectOne(`${environment.apiUrl}/Order`);
      const req2 = httpMock.expectOne(`${environment.apiUrl}/Favorite`);

      req1.flush({ message: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });
      req2.flush({ message: 'Unauthorized' }, { status: 401, statusText: 'Unauthorized' });

      expect(localStorage.getItem('token')).toBeNull();
      expect(localStorage.getItem('userId')).toBeNull();
      expect(localStorage.getItem('phoneNumber')).toBeNull();
      expect(sessionStorage.getItem('quickeats_pending_payment_order_id')).toBeNull();
      expect(profileService.getProfile().phoneNumber).toBe('');
      expect(navCalls.length).toBe(1);
    } finally {
      router.navigate = originalNavigate;
    }
  });

  it('preserves session on 401 from /Auth/login without redirecting', () => {
    const navCalls: unknown[] = [];
    const originalNavigate = router.navigate.bind(router);
    router.navigate = ((commands: any[]) => {
      navCalls.push(commands);
      return Promise.resolve(true);
    }) as typeof router.navigate;

    try {
      http.post(`${environment.apiUrl}/Auth/login`, {}).subscribe({ error: () => {} });
      httpMock
        .expectOne(`${environment.apiUrl}/Auth/login`)
        .flush({ message: 'Invalid Email or Password.' }, { status: 401, statusText: 'Unauthorized' });

      expect(navCalls.length).toBe(0);
    } finally {
      router.navigate = originalNavigate;
    }
  });
});
