import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { AdminPayment } from './admin-payment';
import { environment } from '../../../../environments/environment';

describe('AdminPayment', () => {
  let component: AdminPayment;
  let fixture: ComponentFixture<AdminPayment>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminPayment],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminPayment);
    component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne(`${environment.apiUrl}/Payment/summary`).flush({
      totalCount: 15,
      totalAmount: 5500,
      successfulCount: 10,
      pendingCount: 3,
      failedCount: 2
    });

    const pagedReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged`);
    expect(pagedReq.request.params.get('page')).toBe('1');
    expect(pagedReq.request.params.get('pageSize')).toBe('10');
    pagedReq.flush({
      items: [
        {
          id: 1,
          orderId: 101,
          amount: 350,
          paymentMethod: 'UPI',
          paymentStatus: 'Pending',
          paidAt: new Date()
        }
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

  it('should create and load paged payments and summary without unpaged GET /api/Payment', () => {
    expect(component).toBeTruthy();
    expect(component.totalAmount()).toBe(5500);
    expect(component.successfulCount()).toBe(10);
    expect(component.totalCount()).toBe(15);
    expect(component.totalPages()).toBe(2);
    expect(component.payments().length).toBe(1);
    httpMock.expectNone(`${environment.apiUrl}/Payment`);
  });

  it('resets to page 1 on filter/search change and cancels stale requests', () => {
    component.goToPage(2);
    const page2Req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged` && r.params.get('page') === '2');

    component.onStatusFilterChange('Success');
    expect(page2Req.cancelled).toBe(true);

    const statusReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged` && r.params.get('status') === 'Success');
    expect(statusReq.request.params.get('page')).toBe('1');
    statusReq.flush({ items: [], totalCount: 10, page: 1, pageSize: 10, totalPages: 1 });

    component.onSearchChange('101');
    const searchReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged` && r.params.get('search') === '101');
    expect(searchReq.request.params.get('page')).toBe('1');
    searchReq.flush({ items: [], totalCount: 1, page: 1, pageSize: 10, totalPages: 1 });
  });

  it('sets error state and retries cleanly', () => {
    component.goToPage(2);
    httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged`)
      .flush('Server Error', { status: 500, statusText: 'Error' });

    expect(component.loadError()).toBeTruthy();
    expect(component.isLoading()).toBe(false);

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/Payment/summary`).flush({ totalCount: 15, totalAmount: 5500, successfulCount: 10, pendingCount: 3, failedCount: 2 });
    httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged`).flush({ items: [], totalCount: 15, page: 2, pageSize: 10, totalPages: 2 });
    expect(component.loadError()).toBe('');
  });

  it('does not call API when manual reconciliation confirmation is cancelled', () => {
    const originalConfirm = window.confirm;
    window.confirm = () => false;
    try {
      component.onStatusChange(component.payments()[0], 'Success');
      httpMock.expectNone(`${environment.apiUrl}/Payment/1`);
    } finally {
      window.confirm = originalConfirm;
    }
  });

  it('calls API when Admin confirms manual reconciliation status update', () => {
    const originalConfirm = window.confirm;
    window.confirm = () => true;
    try {
      component.onStatusChange(component.payments()[0], 'Success');
      const req = httpMock.expectOne(`${environment.apiUrl}/Payment/1`);
      expect(req.request.method).toBe('PUT');
      expect(req.request.body).toEqual({ PaymentStatus: 'Success' });
      req.flush({ message: 'Payment updated successfully.' });

      httpMock.expectOne(`${environment.apiUrl}/Payment/summary`).flush({ totalCount: 15, totalAmount: 5850, successfulCount: 11, pendingCount: 2, failedCount: 2 });
      httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged`).flush({ items: [], totalCount: 15, page: 1, pageSize: 10, totalPages: 2 });
    } finally {
      window.confirm = originalConfirm;
    }
  });

  it('refreshes current page and summary after payment deletion', () => {
    const originalConfirm = window.confirm;
    window.confirm = () => true;
    try {
      component.deletePayment(1);
      const delReq = httpMock.expectOne(`${environment.apiUrl}/Payment/1`);
      expect(delReq.request.method).toBe('DELETE');
      delReq.flush({ message: 'Deleted' });

      httpMock.expectOne(`${environment.apiUrl}/Payment/summary`).flush({ totalCount: 14, totalAmount: 5500, successfulCount: 10, pendingCount: 2, failedCount: 2 });
      httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged`).flush({ items: [], totalCount: 14, page: 1, pageSize: 10, totalPages: 2 });
    } finally {
      window.confirm = originalConfirm;
    }
  });

  it('supports filtering by Refund Pending and manual reconciliation to Refunded', () => {
    component.onStatusFilterChange('Refund Pending');
    const filterReq = httpMock.expectOne(
      r => r.url === `${environment.apiUrl}/Payment/paged` && r.params.get('status') === 'Refund Pending'
    );
    const refundPendingPayment = {
      id: 22,
      orderId: 501,
      amount: 420,
      paymentMethod: 'UPI',
      paymentStatus: 'Refund Pending',
      paidAt: new Date()
    };
    filterReq.flush({ items: [refundPendingPayment], totalCount: 1, page: 1, pageSize: 10, totalPages: 1 });

    const originalConfirm = window.confirm;
    window.confirm = () => true;
    try {
      component.onStatusChange(refundPendingPayment, 'Refunded');
      const putReq = httpMock.expectOne(`${environment.apiUrl}/Payment/22`);
      expect(putReq.request.method).toBe('PUT');
      expect(putReq.request.body).toEqual({ PaymentStatus: 'Refunded' });
      putReq.flush({ message: 'Payment updated successfully.' });

      httpMock.expectOne(`${environment.apiUrl}/Payment/summary`).flush({ totalCount: 15, totalAmount: 5500, successfulCount: 10, pendingCount: 2, failedCount: 3 });
      httpMock.expectOne(r => r.url === `${environment.apiUrl}/Payment/paged`).flush({ items: [], totalCount: 0, page: 1, pageSize: 10, totalPages: 1 });
    } finally {
      window.confirm = originalConfirm;
    }
  });
});

