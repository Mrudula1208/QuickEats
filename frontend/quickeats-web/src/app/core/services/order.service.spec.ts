import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { OrderService } from './order.service';
import { environment } from '../../../environments/environment';

describe('OrderService', () => {
  let service: OrderService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(OrderService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('requests server-paged orders with clamped bounds, search, and status', () => {
    service.getPagedOrdersApi(-2, 250, 'totalAmount', true, '  42  ', 'preparing').subscribe();

    const req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Order/paged`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('100');
    expect(req.request.params.get('sortBy')).toBe('totalAmount');
    expect(req.request.params.get('sortDesc')).toBe('true');
    expect(req.request.params.get('search')).toBe('42');
    expect(req.request.params.get('status')).toBe('preparing');

    req.flush({ items: [], totalCount: 0, page: 1, pageSize: 100, totalPages: 0 });
  });

  it('fetches order summary counts and volume', () => {
    service.getOrderSummary().subscribe(summary => {
      expect(summary.total).toBe(25);
      expect(summary.revenue).toBe(15000);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/Order/summary`);
    expect(req.request.method).toBe('GET');
    req.flush({ total: 25, pending: 4, delivered: 20, revenue: 15000 });
  });
});
