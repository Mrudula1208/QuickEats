import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { PaymentService } from './payment.service';
import { environment } from '../../../environments/environment';

describe('PaymentService', () => {
  let service: PaymentService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(PaymentService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('requests server-paged payments with clamped bounds and filter params', () => {
    service.getPagedPayments(0, 250, 'amount', true, '  101  ', 'Pending', 'UPI').subscribe();

    const req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('100');
    expect(req.request.params.get('sortBy')).toBe('amount');
    expect(req.request.params.get('sortDesc')).toBe('true');
    expect(req.request.params.get('search')).toBe('101');
    expect(req.request.params.get('status')).toBe('Pending');
    expect(req.request.params.get('method')).toBe('UPI');

    req.flush({ items: [], totalCount: 0, page: 1, pageSize: 100, totalPages: 0 });
  });

  it('omits status/method when All and fetches payment summary', () => {
    service.getPagedPayments(2, 10, 'paidAt', false, '', 'All', 'All').subscribe();
    const pagedReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged`);
    expect(pagedReq.request.params.has('status')).toBe(false);
    expect(pagedReq.request.params.has('method')).toBe(false);
    pagedReq.flush({ items: [], totalCount: 0, page: 2, pageSize: 10, totalPages: 0 });

    service.getPaymentSummary().subscribe(sum => {
      expect(sum.totalCount).toBe(20);
      expect(sum.totalAmount).toBe(9500);
    });
    const sumReq = httpMock.expectOne(`${environment.apiUrl}/Payment/summary`);
    expect(sumReq.request.method).toBe('GET');
    sumReq.flush({ totalCount: 20, totalAmount: 9500, successfulCount: 15, pendingCount: 3, failedCount: 2 });
  });
});
