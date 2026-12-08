import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { RegisterComponent } from './register';
import { environment } from '../../../../environments/environment';

describe('RegisterComponent', () => {
  let component: RegisterComponent;
  let fixture: ComponentFixture<RegisterComponent>;
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(async () => {
    localStorage.clear();

    await TestBed.configureTestingModule({
      imports: [RegisterComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: RegisterComponent },
          { path: '', component: RegisterComponent }
        ]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    fixture = TestBed.createComponent(RegisterComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('only exposes Customer and Owner role options in public registration UI', () => {
    const roleInputs = Array.from(
      fixture.nativeElement.querySelectorAll('input[name="role"]') as NodeListOf<HTMLInputElement>
    ).map((input) => input.value);

    expect(roleInputs).toEqual(['Customer', 'Owner']);
  });

  it('registers Owner without auto-login and navigates to login awaiting Admin approval', () => {
    const navCalls: any[] = [];
    router.navigate = ((commands: any[]) => {
      navCalls.push(commands);
      return Promise.resolve(true);
    }) as any;

    component.user = {
      name: 'Owner One',
      email: 'owner@test.com',
      phoneNumber: '9876543210',
      password: 'Password@123',
      role: 'Owner'
    };
    component.confirmPassword = 'Password@123';
    component.agreeTerms = true;

    component.register();

    const regReq = httpMock.expectOne(`${environment.apiUrl}/Auth/register`);
    expect(regReq.request.method).toBe('POST');
    regReq.flush({
      message: 'Owner account registered and is pending Admin approval.',
      pendingApproval: true
    });

    httpMock.expectNone(`${environment.apiUrl}/Auth/login`);
    expect(localStorage.getItem('token')).toBeNull();
    expect(navCalls).toEqual([['/login']]);
  });

  it('preserves normal Customer registration and auto-login', () => {
    const navCalls: any[] = [];
    router.navigate = ((commands: any[]) => {
      navCalls.push(commands);
      return Promise.resolve(true);
    }) as any;

    component.user = {
      name: 'Customer One',
      email: 'cust@test.com',
      phoneNumber: '9876543210',
      password: 'Password@123',
      role: 'Customer'
    };
    component.confirmPassword = 'Password@123';
    component.agreeTerms = true;

    component.register();

    const regReq = httpMock.expectOne(`${environment.apiUrl}/Auth/register`);
    regReq.flush({ message: 'User registered successfully.', pendingApproval: false });

    const loginReq = httpMock.expectOne(`${environment.apiUrl}/Auth/login`);
    expect(loginReq.request.method).toBe('POST');
    loginReq.flush({
      id: 42,
      token: 'jwt-token',
      name: 'Customer One',
      email: 'cust@test.com',
      role: 'Customer',
      profileImageUrl: ''
    });

    expect(localStorage.getItem('token')).toBe('jwt-token');
    expect(localStorage.getItem('role')).toBe('Customer');
    expect(navCalls).toEqual([['/']]);
  });
});

