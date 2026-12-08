import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { HeaderComponent } from './header';
import { environment } from '../../../environments/environment';

function createValidToken(role = 'Customer'): string {
  const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
  const payload = btoa(JSON.stringify({
    sub: '12',
    role,
    exp: Math.floor(Date.now() / 1000) + 3600
  }));
  return `${header}.${payload}.sig`;
}

describe('HeaderComponent', () => {
  let component: HeaderComponent;
  let fixture: ComponentFixture<HeaderComponent>;
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [HeaderComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    fixture = TestBed.createComponent(HeaderComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
    expect(component.isLoggedIn()).toBe(false);
    expect(component.unreadCount()).toBe(0);
  });

  it('loads unread notifications reactively for authenticated user and resets header state on logout', async () => {
    localStorage.setItem('token', createValidToken('Customer'));
    localStorage.setItem('name', 'Riya');
    localStorage.setItem('role', 'Customer');

    const authedFixture = TestBed.createComponent(HeaderComponent);
    const authedComponent = authedFixture.componentInstance;

    const unreadReq = httpMock.expectOne(`${environment.apiUrl}/Notification/unread-count`);
    unreadReq.flush(4);

    await authedFixture.whenStable();

    expect(authedComponent.isLoggedIn()).toBe(true);
    expect(authedComponent.userName()).toBe('Riya');
    expect(authedComponent.unreadCount()).toBe(4);
    expect(authedFixture.nativeElement.textContent).toContain('Riya');
    expect(authedFixture.nativeElement.textContent).toContain('4');

    let navigatedTo: unknown[] = [];
    router.navigate = ((commands: unknown[]) => {
      navigatedTo = commands;
      return Promise.resolve(true);
    }) as Router['navigate'];

    authedComponent.logout();
    await authedFixture.whenStable();

    expect(authedComponent.isLoggedIn()).toBe(false);
    expect(authedComponent.userName()).toBe('');
    expect(authedComponent.isCustomer()).toBe(false);
    expect(authedComponent.unreadCount()).toBe(0);
    expect(localStorage.getItem('token')).toBeNull();
    expect(navigatedTo).toEqual(['/']);
  });
});
