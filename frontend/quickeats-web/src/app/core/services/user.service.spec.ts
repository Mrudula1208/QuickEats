import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { UserService } from './user.service';
import { environment } from '../../../environments/environment';

describe('UserService', () => {
  let service: UserService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(UserService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('requests server-paged users with clamped bounds and filter params', () => {
    service.getPagedUsers(0, 500, 'name', false, '  alice ', 'Owner', true).subscribe();

    const req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('100');
    expect(req.request.params.get('sortBy')).toBe('name');
    expect(req.request.params.get('sortDesc')).toBe('false');
    expect(req.request.params.get('search')).toBe('alice');
    expect(req.request.params.get('role')).toBe('Owner');
    expect(req.request.params.get('isActive')).toBe('true');

    req.flush({ items: [], totalCount: 0, page: 1, pageSize: 100, totalPages: 0 });
  });

  it('omits role param when role is All and fetches summary counts', () => {
    service.getPagedUsers(2, 10, 'createdAt', true, '', 'All', null).subscribe();
    const pagedReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/User/paged`);
    expect(pagedReq.request.params.has('role')).toBe(false);
    expect(pagedReq.request.params.has('isActive')).toBe(false);
    pagedReq.flush({ items: [], totalCount: 0, page: 2, pageSize: 10, totalPages: 0 });

    service.getUserSummary().subscribe(summary => {
      expect(summary.total).toBe(12);
    });
    const summaryReq = httpMock.expectOne(`${environment.apiUrl}/User/summary`);
    expect(summaryReq.request.method).toBe('GET');
    summaryReq.flush({ total: 12, customers: 8, owners: 3, admins: 1 });
  });
});
