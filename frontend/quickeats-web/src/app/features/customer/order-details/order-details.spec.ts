import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { OrderDetailsComponent } from './order-details';
import { environment } from '../../../../environments/environment';

describe('OrderDetailsComponent', () => {
  let component: OrderDetailsComponent;
  let fixture: ComponentFixture<OrderDetailsComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [OrderDetailsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ id: '55' })
            }
          }
        }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OrderDetailsComponent);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads order and delivery details cleanly', async () => {
    const orderReq = httpMock.expectOne(`${environment.apiUrl}/Order/55`);
    expect(orderReq.request.method).toBe('GET');
    orderReq.flush({
      id: 55,
      userId: 7,
      customerName: 'Asha',
      restaurantId: 10,
      restaurantName: 'Spice House',
      deliveryAddress: '123 MG Road',
      phoneNumber: '9876543210',
      paymentMethod: 'UPI',
      totalAmount: 420,
      status: 'Confirmed',
      paymentStatus: 'Success',
      createdAt: '2026-06-01T10:00:00Z',
      items: [{ menuItemId: 1, name: 'Biryani', quantity: 2, unitPrice: 210, totalPrice: 420 }]
    });

    const delReq = httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/order/55`);
    delReq.flush({
      id: 9,
      orderId: 55,
      deliveryPartnerId: 3,
      deliveryPartnerName: 'Rohit',
      deliveryStatus: 'Assigned'
    });

    await fixture.whenStable();

    expect(component.isLoading()).toBe(false);
    expect(component.selectedOrder()?.id).toBe(55);
    expect(component.delivery()?.deliveryPartnerName).toBe('Rohit');
    expect(component.canCancel()).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Spice House');
  });

  it('cancels an eligible order and preserves status if API cancellation fails', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Order/55`).flush({
      id: 55,
      status: 'Pending',
      restaurantName: 'Cafe',
      totalAmount: 200,
      items: []
    });
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/order/55`).flush(null, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    // Error keeps order Pending
    component.cancelOrder();
    const failCancelReq = httpMock.expectOne(`${environment.apiUrl}/Order/55/cancel`);
    expect(failCancelReq.request.method).toBe('PATCH');
    failCancelReq.flush({ message: 'Failed' }, { status: 400, statusText: 'Bad Request' });
    expect(component.selectedOrder()?.status).toBe('Pending');

    // Success updates order signal to Cancelled
    component.cancelOrder();
    httpMock.expectOne(`${environment.apiUrl}/Order/55/cancel`).flush({ message: 'Cancelled' });
    await fixture.whenStable();
    expect(component.selectedOrder()?.status).toBe('Cancelled');
    expect(component.canCancel()).toBe(false);
  });

  it('handles order load failure cleanly', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Order/55`).flush({ message: 'Not found' }, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(component.isLoading()).toBe(false);
    expect(component.selectedOrder()).toBeUndefined();
  });
});
