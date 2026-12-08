import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { AdminOwners } from './admin-owners';
import { environment } from '../../../../environments/environment';

describe('AdminOwners', () => {
  let component: AdminOwners;
  let fixture: ComponentFixture<AdminOwners>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminOwners],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminOwners);
    component = fixture.componentInstance;
    fixture.detectChanges();

    const req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    expect(req.request.params.get('role')).toBe('Owner');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('10');
    req.flush({
      items: [
        { id: 10, name: 'Chef Raj', email: 'raj@kitchen.com', phoneNumber: '9888888888', role: 'Owner', isActive: true, createdAt: '2026-01-01T00:00:00Z' }
      ],
      totalCount: 12,
      page: 1,
      pageSize: 10,
      totalPages: 2
    });

    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads Owners server page 1 with role=Owner and preserves total count', () => {
    expect(component.owners().length).toBe(1);
    expect(component.totalOwnersCount()).toBe(12);
    expect(component.totalCount()).toBe(12);
    expect(component.totalPages()).toBe(2);
    httpMock.expectNone(`${environment.apiUrl}/User`);
  });

  it('resets to page 1 when owner search changes and preserves role=Owner', () => {
    component.goToPage(2);
    const p2Req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    expect(p2Req.request.params.get('page')).toBe('2');
    p2Req.flush({ items: [], totalCount: 12, page: 2, pageSize: 10, totalPages: 2 });

    component.onSearchChange('raj');
    const searchReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    expect(searchReq.request.params.get('page')).toBe('1');
    expect(searchReq.request.params.get('role')).toBe('Owner');
    expect(searchReq.request.params.get('search')).toBe('raj');
    searchReq.flush({ items: [], totalCount: 1, page: 1, pageSize: 10, totalPages: 1 });

    expect(component.totalOwnersCount()).toBe(12);
    expect(component.totalCount()).toBe(1);
  });
});
