import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { AdminOrders } from './admin-order';
import { environment } from '../../../../environments/environment';

describe('AdminOrders', () => {
  let component: AdminOrders;
  let fixture: ComponentFixture<AdminOrders>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminOrders],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminOrders);
    component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne(`${environment.apiUrl}/Order/summary`).flush({
      total: 22,
      pending: 5,
      delivered: 15,
      revenue: 12500
    });

    const pagedReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Order/paged`);
    expect(pagedReq.request.params.get('page')).toBe('1');
    expect(pagedReq.request.params.get('pageSize')).toBe('10');
    pagedReq.flush({
      items: [
        {
          id: 101,
          userId: 5,
          customerName: 'Asha',
          restaurantId: 3,
          restaurantName: 'Spice Hub',
          deliveryAddress: 'MG Road',
          phoneNumber: '9999999999',
          paymentMethod: 'UPI',
          paymentStatus: 'Success',
          totalAmount: 450,
          status: 'Ready for Pickup',
          createdAt: '2026-01-01T00:00:00Z',
          items: []
        }
      ],
      totalCount: 22,
      page: 1,
      pageSize: 10,
      totalPages: 3
    });

    httpMock.expectOne(`${environment.apiUrl}/User/delivery-partners`).flush([]);
    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should create and load server-side order summary and page 1', () => {
    expect(component).toBeTruthy();
    expect(component.stats().total).toBe(22);
    expect(component.totalCount()).toBe(22);
    expect(component.totalPages()).toBe(3);
    expect(component.orders().length).toBe(1);
    httpMock.expectNone(`${environment.apiUrl}/Order`);
  });

  it('resets to page 1 when status filter or search changes and supports page navigation', () => {
    component.goToPage(2);
    const page2Req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Order/paged`);
    expect(page2Req.request.params.get('page')).toBe('2');
    page2Req.flush({ items: [], totalCount: 22, page: 2, pageSize: 10, totalPages: 3 });

    component.onStatusChange('delivered');
    const statusReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Order/paged`);
    expect(statusReq.request.params.get('page')).toBe('1');
    expect(statusReq.request.params.get('status')).toBe('delivered');
    statusReq.flush({ items: [], totalCount: 15, page: 1, pageSize: 10, totalPages: 2 });

    component.onSearchChange('101');
    const searchReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Order/paged`);
    expect(searchReq.request.params.get('page')).toBe('1');
    expect(searchReq.request.params.get('search')).toBe('101');
    searchReq.flush({ items: [], totalCount: 1, page: 1, pageSize: 10, totalPages: 1 });
  });

  it('cancels stale in-flight paged order request when status changes', () => {
    component.goToPage(2);
    const req1 = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Order/paged` && r.params.get('page') === '2');

    component.onStatusChange('delivered');
    expect(req1.cancelled).toBe(true);

    const req2 = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Order/paged` && r.params.get('status') === 'delivered');
    req2.flush({
      items: [
        {
          id: 202, userId: 6, customerName: 'Ravi', restaurantId: 4, restaurantName: 'Curry Co',
          deliveryAddress: 'BTM', phoneNumber: '9888888888', paymentMethod: 'Cash On Delivery',
          paymentStatus: 'Pending', totalAmount: 300, status: 'Delivered', createdAt: '2026-01-01T00:00:00Z', items: []
        }
      ],
      totalCount: 15,
      page: 1,
      pageSize: 10,
      totalPages: 2
    });

    expect(component.currentPage()).toBe(1);
    expect(component.orders()[0].id).toBe(202);
  });
});

