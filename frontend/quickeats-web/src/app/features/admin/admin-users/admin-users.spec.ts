import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { AdminUsers } from './admin-users';
import { environment } from '../../../../environments/environment';

describe('AdminUsers', () => {
  let component: AdminUsers;
  let fixture: ComponentFixture<AdminUsers>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminUsers],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminUsers);
    component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne(`${environment.apiUrl}/User/summary`).flush({
      total: 15,
      customers: 10,
      owners: 4,
      admins: 1
    });

    const pagedReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    expect(pagedReq.request.params.get('page')).toBe('1');
    expect(pagedReq.request.params.get('pageSize')).toBe('10');
    pagedReq.flush({
      items: [
        { id: 1, name: 'Alice', email: 'alice@test.com', phoneNumber: '9999999999', role: 'Customer', isActive: true, createdAt: '2026-01-01T00:00:00Z' }
      ],
      totalCount: 15,
      page: 1,
      pageSize: 10,
      totalPages: 2
    });

    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads server summary and page 1 without fetching unpaged users', () => {
    expect(component.counts().total).toBe(15);
    expect(component.totalCount()).toBe(15);
    expect(component.totalPages()).toBe(2);
    expect(component.users().length).toBe(1);
    httpMock.expectNone(`${environment.apiUrl}/User`);
  });

  it('resets to page 1 when search, role, or status filter changes', () => {
    component.goToPage(2);
    const p2Req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    expect(p2Req.request.params.get('page')).toBe('2');
    p2Req.flush({ items: [], totalCount: 15, page: 2, pageSize: 10, totalPages: 2 });

    component.onRoleChange('Owner');
    const roleReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    expect(roleReq.request.params.get('page')).toBe('1');
    expect(roleReq.request.params.get('role')).toBe('Owner');
    roleReq.flush({ items: [], totalCount: 4, page: 1, pageSize: 10, totalPages: 1 });

    component.onSearchChange('ravi');
    const searchReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    expect(searchReq.request.params.get('page')).toBe('1');
    expect(searchReq.request.params.get('search')).toBe('ravi');
    searchReq.flush({ items: [], totalCount: 1, page: 1, pageSize: 10, totalPages: 1 });
  });

  it('sets error state when paged request fails', () => {
    component.goToPage(2);
    const req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    req.flush('Server error', { status: 500, statusText: 'Server Error' });

    expect(component.loadError()).toBeTruthy();
    expect(component.isLoading()).toBe(false);
  });

  it('cancels stale in-flight paged request when filter changes', () => {
    component.goToPage(2);
    const req1 = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged` && r.params.get('page') === '2');

    component.onRoleChange('Admin');
    expect(req1.cancelled).toBe(true);

    const req2 = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged` && r.params.get('role') === 'Admin');
    req2.flush({
      items: [{ id: 99, name: 'Admin User', email: 'admin@test.com', phoneNumber: '9000000000', role: 'Admin', isActive: true, createdAt: '2026-01-01T00:00:00Z' }],
      totalCount: 1,
      page: 1,
      pageSize: 10,
      totalPages: 1
    });

    expect(component.currentPage()).toBe(1);
    expect(component.users()[0].role).toBe('Admin');
  });
});
