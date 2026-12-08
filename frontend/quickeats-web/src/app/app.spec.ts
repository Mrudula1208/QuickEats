import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';
import { adminGuard } from './guards/admin.guard';
import { authGuard } from './guards/auth.guard';
import { customerGuard } from './guards/customer.guard';
import { deliveryPartnerGuard } from './guards/delivery-partner.guard';
import { ownerGuard } from './guards/owner.guard';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([])]
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('should have correct title', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance as any;
    expect(app.title()).toBe('quickeats-web');
  });

  it('places wildcard fallback last and preserves role guards and lazy-loaded routes', async () => {
    expect(routes[routes.length - 1]).toEqual({ path: '**', redirectTo: '' });

    const customerShell = routes.find(r => r.path === '' && Array.isArray(r.children));
    expect(customerShell?.children?.some(r => r.path === 'cart' && r.canActivate?.includes(customerGuard))).toBe(true);
    expect(customerShell?.children?.some(r => r.path === 'notifications' && r.canActivate?.includes(authGuard))).toBe(true);

    const adminDashboard = routes.find(r => r.path === 'admin/dashboard');
    expect(adminDashboard?.canActivate).toContain(adminGuard);
    expect(typeof adminDashboard?.loadComponent).toBe('function');

    const ownerRoute = routes.find(r => r.path === 'owner');
    expect(ownerRoute?.canActivate).toContain(ownerGuard);
    expect(typeof ownerRoute?.loadComponent).toBe('function');

    const deliveryRoute = routes.find(r => r.path === 'delivery');
    expect(deliveryRoute?.canActivate).toContain(deliveryPartnerGuard);
    expect(deliveryRoute?.children?.length).toBeGreaterThanOrEqual(6);

    const lazyLoaders = [
      ...routes.filter(r => typeof r.loadComponent === 'function').map(r => r.loadComponent!),
      ...(customerShell?.children?.filter(r => typeof r.loadComponent === 'function').map(r => r.loadComponent!) ?? []),
      ...(deliveryRoute?.children?.filter(r => typeof r.loadComponent === 'function').map(r => r.loadComponent!) ?? [])
    ];

    const resolvedComponents = await Promise.all(lazyLoaders.map(loader => loader()));
    expect(resolvedComponents.every(Boolean)).toBe(true);
  });
});
