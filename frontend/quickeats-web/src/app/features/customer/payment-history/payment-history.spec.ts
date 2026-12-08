import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { PaymentHistoryComponent } from './payment-history';
import { AuthService } from '../../../core/services/auth.service';
import { environment } from '../../../../environments/environment';

function createValidToken(userId: number | string = 42, role = 'Customer'): string {
  const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
  const payload = btoa(JSON.stringify({
    'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier': String(userId),
    role,
    exp: Math.floor(Date.now() / 1000) + 3600
  }));
  return `${header}.${payload}.sig`;
}

describe('PaymentHistoryComponent', () => {
  let component: PaymentHistoryComponent;
  let fixture: ComponentFixture<PaymentHistoryComponent>;
  let httpMock: HttpTestingController;
  let router: Router;
  let authService: AuthService;

  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [PaymentHistoryComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'login', component: PaymentHistoryComponent }]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    authService = TestBed.inject(AuthService);
    fixture = TestBed.createComponent(PaymentHistoryComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('skips API request when session token is missing', () => {
    expect(component).toBeTruthy();
    httpMock.expectNone(`${environment.apiUrl}/Payment/user/0`);
    expect(component.isLoading()).toBe(false);
    expect(component.loadError()).toBeTruthy();
  });

  it('logs out and redirects to /login when localStorage userId does not match JWT identity', () => {
    localStorage.setItem('token', createValidToken(42, 'Customer'));
    localStorage.setItem('userId', '99');

    let navigatedTo: unknown[] = [];
    router.navigate = ((commands: unknown[]) => {
      navigatedTo = commands;
      return Promise.resolve(true);
    }) as Router['navigate'];

    const logoutSpy = vi.spyOn(authService, 'logout');

    component.loadPayments();

    httpMock.expectNone(`${environment.apiUrl}/Payment/user/99`);
    httpMock.expectNone(`${environment.apiUrl}/Payment/user/42`);
    expect(logoutSpy).toHaveBeenCalled();
    expect(navigatedTo).toEqual(['/login']);
    expect(localStorage.getItem('token')).toBeNull();
    expect(localStorage.getItem('userId')).toBeNull();
    expect(component.isLoading()).toBe(false);
  });

  it('logs out and redirects to /login when userId is invalid or missing even with a token', () => {
    localStorage.setItem('token', createValidToken(42, 'Customer'));
    localStorage.setItem('userId', 'invalid-id');

    let navigatedTo: unknown[] = [];
    router.navigate = ((commands: unknown[]) => {
      navigatedTo = commands;
      return Promise.resolve(true);
    }) as Router['navigate'];

    component.loadPayments();

    httpMock.expectNone(`${environment.apiUrl}/Payment/user/42`);
    expect(navigatedTo).toEqual(['/login']);
    expect(localStorage.getItem('token')).toBeNull();
    expect(component.isLoading()).toBe(false);
  });

  it('loads payments when JWT userId and localStorage userId match', async () => {
    localStorage.setItem('token', createValidToken(42, 'Customer'));
    localStorage.setItem('userId', '42');
    component.loadPayments();

    const req = httpMock.expectOne(`${environment.apiUrl}/Payment/user/42`);
    req.flush([
      {
        id: 10,
        orderId: 501,
        amount: 320,
        paymentMethod: 'UPI',
        paymentStatus: 'Success',
        paidAt: new Date().toISOString()
      }
    ]);

    await fixture.whenStable();
    expect(component.isLoading()).toBe(false);
    expect(component.loadError()).toBe('');
    expect(component.payments().length).toBe(1);
    expect(fixture.nativeElement.textContent).toContain('320');
  });
});
