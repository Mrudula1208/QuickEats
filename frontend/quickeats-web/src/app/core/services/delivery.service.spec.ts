import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { DeliveryService } from './delivery.service';
import { environment } from '../../../environments/environment';

describe('DeliveryService', () => {
  let service: DeliveryService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(DeliveryService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('requests server-paged deliveries with clamped bounds and filter params', () => {
    service.getPagedDeliveries(0, 300, 'status', false, '  raj ', 'Picked Up').subscribe();

    const req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/OrderDelivery/paged`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('100');
    expect(req.request.params.get('sortBy')).toBe('status');
    expect(req.request.params.get('sortDesc')).toBe('false');
    expect(req.request.params.get('search')).toBe('raj');
    expect(req.request.params.get('status')).toBe('Picked Up');

    req.flush({ items: [], totalCount: 0, page: 1, pageSize: 100, totalPages: 0 });
  });

  it('fetches delivery summary counts', () => {
    service.getDeliverySummary().subscribe(sum => {
      expect(sum.total).toBe(14);
      expect(sum.active).toBe(5);
      expect(sum.completed).toBe(9);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/summary`);
    expect(req.request.method).toBe('GET');
    req.flush({ total: 14, active: 5, completed: 9 });
  });
});
