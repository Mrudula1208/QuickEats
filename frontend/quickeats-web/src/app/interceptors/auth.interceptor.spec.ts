import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { authInterceptor, isApiAuthEligibleUrl } from './auth.interceptor';
import { environment } from '../../environments/environment';

describe('authInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting()
      ]
    });
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('attaches Bearer token only to configured API requests excluding login and register', () => {
    localStorage.setItem('token', 'valid-token-value');

    http.get(`${environment.apiUrl}/Order`).subscribe();
    const apiReq = httpMock.expectOne(`${environment.apiUrl}/Order`);
    expect(apiReq.request.headers.get('Authorization')).toBe('Bearer valid-token-value');
    apiReq.flush([]);

    http.post(`${environment.apiUrl}/Auth/login`, {}).subscribe();
    const loginReq = httpMock.expectOne(`${environment.apiUrl}/Auth/login`);
    expect(loginReq.request.headers.has('Authorization')).toBe(false);
    loginReq.flush({});

    http.post(`${environment.apiUrl}/Auth/register`, {}).subscribe();
    const regReq = httpMock.expectOne(`${environment.apiUrl}/Auth/register`);
    expect(regReq.request.headers.has('Authorization')).toBe(false);
    regReq.flush({});

    http.get('https://external.example.com/api/Order').subscribe();
    const externalReq = httpMock.expectOne('https://external.example.com/api/Order');
    expect(externalReq.request.headers.has('Authorization')).toBe(false);
    externalReq.flush({});
  });

  it('handles relative and absolute API base URLs accurately', () => {
    expect(isApiAuthEligibleUrl('/api/Order/1', '/api')).toBe(true);
    expect(isApiAuthEligibleUrl('/api/Auth/login', '/api')).toBe(false);
    expect(isApiAuthEligibleUrl('https://evil.example/api/Order', '/api')).toBe(false);
    expect(isApiAuthEligibleUrl('https://quickeats.somee.com/api/Order', 'https://quickeats.somee.com/api')).toBe(true);
    expect(isApiAuthEligibleUrl('https://other.somee.com/api/Order', 'https://quickeats.somee.com/api')).toBe(false);
  });
});
