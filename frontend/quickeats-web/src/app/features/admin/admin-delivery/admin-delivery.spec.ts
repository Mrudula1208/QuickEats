import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { AdminDelivery } from './admin-delivery';
import { environment } from '../../../../environments/environment';

describe('AdminDelivery', () => {
  let component: AdminDelivery;
  let fixture: ComponentFixture<AdminDelivery>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminDelivery],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminDelivery);
    component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/summary`).flush({
      total: 15,
      active: 4,
      completed: 11
    });

    const pagedReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/OrderDelivery/paged`);
    expect(pagedReq.request.params.get('page')).toBe('1');
    expect(pagedReq.request.params.get('pageSize')).toBe('10');
    pagedReq.flush({
      items: [
        {
          id: 7,
          orderId: 201,
          deliveryPartnerId: 9,
          deliveryPartnerName: 'Ramesh',
          deliveryStatus: 'Assigned',
          assignedAt: '2026-01-01T00:00:00Z'
        }
      ],
      totalCount: 15,
      page: 1,
      pageSize: 10,
      totalPages: 2
    });

    httpMock.expectOne(`${environment.apiUrl}/User/delivery-partners`).flush([
      { id: 9, name: 'Ramesh', email: 'r@q.com', phoneNumber: '9999999999', isActive: true, activeDeliveriesCount: 1, completedDeliveriesCount: 2, createdAt: '2026-01-01T00:00:00Z' }
    ]);

    const readyOrdersReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Order/paged`);
    expect(readyOrdersReq.request.params.get('status')).toBe('Ready for Pickup');
    readyOrdersReq.flush({ items: [], totalCount: 0, page: 1, pageSize: 100, totalPages: 0 });
    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should create and load paged deliveries, summary, partners, and ready orders', () => {
    expect(component).toBeTruthy();
    expect(component.stats().total).toBe(15);
    expect(component.stats().active).toBe(4);
    expect(component.stats().completed).toBe(11);
    expect(component.stats().activePartnersCount).toBe(1);
    expect(component.totalCount()).toBe(15);
    expect(component.totalPages()).toBe(2);
    expect(component.deliveries().length).toBe(1);
    httpMock.expectNone(`${environment.apiUrl}/OrderDelivery`);
    httpMock.expectNone(`${environment.apiUrl}/Order`);
  });

  it('resets to page 1 on status/search filter change and cancels stale requests', () => {
    component.goToPage(2);
    const page2Req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/OrderDelivery/paged` && r.params.get('page') === '2');

    component.onStatusChange('Delivered');
    expect(page2Req.cancelled).toBe(true);

    const statusReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/OrderDelivery/paged` && r.params.get('status') === 'Delivered');
    expect(statusReq.request.params.get('page')).toBe('1');
    statusReq.flush({ items: [], totalCount: 11, page: 1, pageSize: 10, totalPages: 2 });

    component.onSearchChange('Ramesh');
    const searchReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/OrderDelivery/paged` && r.params.get('search') === 'Ramesh');
    expect(searchReq.request.params.get('page')).toBe('1');
    searchReq.flush({ items: [], totalCount: 1, page: 1, pageSize: 10, totalPages: 1 });
  });

  it('sets error state and retries cleanly when paged delivery load fails', () => {
    component.goToPage(2);
    const errReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/OrderDelivery/paged`);
    errReq.flush('Server failure', { status: 500, statusText: 'Error' });

    expect(component.loadError()).toBeTruthy();
    expect(component.isLoading()).toBe(false);

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/summary`).flush({ total: 15, active: 4, completed: 11 });
    httpMock.expectOne(r => r.url === `${environment.apiUrl}/OrderDelivery/paged`).flush({ items: [], totalCount: 15, page: 2, pageSize: 10, totalPages: 2 });
    httpMock.expectOne(`${environment.apiUrl}/User/delivery-partners`).flush([]);
    httpMock.expectOne(r => r.url === `${environment.apiUrl}/Order/paged`).flush({ items: [], totalCount: 0, page: 1, pageSize: 100, totalPages: 0 });
    expect(component.loadError()).toBe('');
  });
});

