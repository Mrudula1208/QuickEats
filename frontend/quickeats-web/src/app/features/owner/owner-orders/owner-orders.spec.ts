import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { OwnerOrdersComponent } from './owner-orders';
import { environment } from '../../../../environments/environment';

describe('OwnerOrdersComponent', () => {
  let component: OwnerOrdersComponent;
  let fixture: ComponentFixture<OwnerOrdersComponent>;
  let httpMock: HttpTestingController;

  const sampleOrders = [
    {
      id: 1,
      userId: 5,
      customerName: 'Asha',
      restaurantId: 10,
      restaurantName: 'Spice House',
      deliveryAddress: 'BTM',
      phoneNumber: '9888888888',
      paymentMethod: 'UPI',
      totalAmount: 450,
      status: 'Delivered',
      paymentStatus: 'Success',
      createdAt: '2026-06-01T10:00:00Z',
      items: []
    },
    {
      id: 2,
      userId: 6,
      customerName: 'Ravi',
      restaurantId: 10,
      restaurantName: 'Spice House',
      deliveryAddress: 'HSR',
      phoneNumber: '9777777777',
      paymentMethod: 'Cash On Delivery',
      totalAmount: 300,
      status: 'Pending',
      paymentStatus: 'Pending',
      createdAt: '2026-06-02T10:00:00Z',
      items: []
    }
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [OwnerOrdersComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OwnerOrdersComponent);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    httpMock.verify();
  });

  it('loads owner orders sorted by workflow priority and supports status filtering', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Order/owner`).flush(sampleOrders);
    await fixture.whenStable();

    expect(component.isLoading()).toBe(false);
    expect(component.orders().map(o => o.id)).toEqual([2, 1]); // Pending before Delivered
    expect(component.counts().pending).toBe(1);
    expect(component.counts().delivered).toBe(1);

    component.selectedFilter.set('Pending');
    expect(component.filteredOrders().length).toBe(1);
    expect(component.filteredOrders()[0].id).toBe(2);
  });

  it('sends permitted status transitions and handles API error responses', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Order/owner`).flush(sampleOrders);
    await fixture.whenStable();

    const pendingOrder = component.orders()[0];

    // Confirm order -> PUT /Order/2 with status 'Confirmed'
    component.confirmOrder(pendingOrder);
    const confirmReq = httpMock.expectOne(`${environment.apiUrl}/Order/2`);
    expect(confirmReq.request.method).toBe('PUT');
    expect(confirmReq.request.body).toEqual({ status: 'Confirmed' });
    confirmReq.flush({ message: 'Confirmed' });
    httpMock.expectOne(`${environment.apiUrl}/Order/owner`).flush(sampleOrders);

    // Invalid transition / API failure surfaces gracefully without reloading
    component.markReadyForPickup(pendingOrder);
    const failReq = httpMock.expectOne(`${environment.apiUrl}/Order/2`);
    expect(failReq.request.body).toEqual({ status: 'Ready for Pickup' });
    failReq.flush({ message: 'Invalid order transition' }, { status: 400, statusText: 'Bad Request' });
    httpMock.expectNone(`${environment.apiUrl}/Order/owner`);

    // Cancel requires confirmation
    vi.stubGlobal('confirm', () => false);
    component.cancelOrder(pendingOrder);
    httpMock.expectNone(`${environment.apiUrl}/Order/2`);

    vi.stubGlobal('confirm', () => true);
    component.cancelOrder(pendingOrder);
    const cancelReq = httpMock.expectOne(`${environment.apiUrl}/Order/2`);
    expect(cancelReq.request.body).toEqual({ status: 'Cancelled' });
    cancelReq.flush({ message: 'Cancelled' });
    httpMock.expectOne(`${environment.apiUrl}/Order/owner`).flush([]);
  });

  it('sets loadError when GET /Order/owner fails and recovers on retry', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Order/owner`).flush({ message: 'Failed' }, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(component.isLoading()).toBe(false);
    expect(component.loadError()).toBe('Could not load orders. Please try again.');

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/Order/owner`).flush([]);
    await fixture.whenStable();
    expect(component.loadError()).toBeNull();
  });
});
