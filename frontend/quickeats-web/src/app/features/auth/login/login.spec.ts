import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, Router, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { LoginComponent } from './login';
import { environment } from '../../../../environments/environment';

describe('LoginComponent', () => {
  let component: LoginComponent;
  let fixture: ComponentFixture<LoginComponent>;
  let httpMock: HttpTestingController;
  let router: Router;

  const makeJwt = (role: string): string => {
    const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
    const payload = btoa(
      JSON.stringify({
        'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': role,
        exp: Math.floor(Date.now() / 1000) + 3600
      })
    );
    return `${header}.${payload}.sig`;
  };

  const setupWithReturnUrl = async (returnUrl: string | null) => {
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              queryParamMap: {
                get: (key: string) => (key === 'returnUrl' ? returnUrl : null)
              }
            }
          }
        }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    fixture = TestBed.createComponent(LoginComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
  };

  afterEach(() => {
    httpMock?.verify();
    localStorage.clear();
  });

  it('should create', async () => {
    await setupWithReturnUrl(null);
    expect(component).toBeTruthy();
  });

  it('ignores unsafe external, protocol-relative, and backslash returnUrls after Customer login', async () => {
    for (const unsafeUrl of ['//evil.com', '/\\evil.com', 'https://evil.com/steal', '/login']) {
      await setupWithReturnUrl(unsafeUrl);
      let navigatedUrl = '';
      router.navigateByUrl = ((url: string) => {
        navigatedUrl = url;
        return Promise.resolve(true);
      }) as typeof router.navigateByUrl;
      router.navigate = ((commands: unknown[]) => {
        navigatedUrl = String(commands[0]);
        return Promise.resolve(true);
      }) as typeof router.navigate;

      component.loginUser = { email: 'cust@test.com', password: 'Password@1' };
      component.login();

      httpMock.expectOne(`${environment.apiUrl}/Auth/login`).flush({
        id: 5,
        token: makeJwt('Customer'),
        name: 'Cust',
        email: 'cust@test.com',
        role: 'Customer',
        profileImageUrl: ''
      });

      expect(navigatedUrl).toBe('/');
    }
  });

  it('navigates to safe internal returnUrl after Customer login', async () => {
    await setupWithReturnUrl('/checkout');
    let navigatedUrl = '';
    router.navigateByUrl = ((url: string) => {
      navigatedUrl = url;
      return Promise.resolve(true);
    }) as typeof router.navigateByUrl;

    component.loginUser = { email: 'cust@test.com', password: 'Password@1' };
    component.login();

    httpMock.expectOne(`${environment.apiUrl}/Auth/login`).flush({
      id: 5,
      token: makeJwt('Customer'),
      name: 'Cust',
      email: 'cust@test.com',
      role: 'Customer',
      profileImageUrl: ''
    });

    expect(navigatedUrl).toBe('/checkout');
  });
});
