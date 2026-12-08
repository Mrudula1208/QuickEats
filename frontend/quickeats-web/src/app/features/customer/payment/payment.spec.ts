import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { PaymentComponent } from './payment';
import { CheckoutDataService } from '../../../core/services/checkout-data.service';
import { environment } from '../../../../environments/environment';

describe('PaymentComponent', () => {
  let component: PaymentComponent;
  let fixture: ComponentFixture<PaymentComponent>;
  let httpMock: HttpTestingController;
  let checkoutData: CheckoutDataService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PaymentComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'orders', component: PaymentComponent },
          { path: 'cart', component: PaymentComponent }
        ]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    checkoutData = TestBed.inject(CheckoutDataService);
    checkoutData.address = '123 Main Street';
    checkoutData.phone = '9876543210';
    checkoutData.paymentMethod = 'UPI';
    checkoutData.total = 365;
    checkoutData.createdOrderId = null;
    checkoutData.cartItems = [
      {
        menu: {
          id: 1,
          restaurantId: 10,
          name: 'Pizza',
          description: '',
          price: 300,
          imageUrl: '',
          isAvailable: true,
          category: 'Pizza',
          isVeg: true,
          isBestseller: false,
          discountPercent: 0
        },
        quantity: 1
      }
    ];

    fixture = TestBed.createComponent(PaymentComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
    sessionStorage.clear();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('preserves createdOrderId on payment failure and retries payment without creating a duplicate order', () => {
    component.payNow();

    const createOrderReq = httpMock.expectOne(`${environment.apiUrl}/Order`);
    expect(createOrderReq.request.method).toBe('POST');
    createOrderReq.flush(55);

    const firstPaymentReq = httpMock.expectOne(`${environment.apiUrl}/Payment`);
    expect(firstPaymentReq.request.method).toBe('POST');
    firstPaymentReq.flush({ message: 'Payment failed' }, { status: 400, statusText: 'Bad Request' });

    expect(component.createdOrderId()).toBe(55);
    expect(component.paymentFailed()).toBe(true);
    expect(component.isProcessing()).toBe(false);

    // Retry payment: must NOT issue another POST /Order
    component.payNow();
    httpMock.expectNone(`${environment.apiUrl}/Order`);

    const retryPaymentReq = httpMock.expectOne(`${environment.apiUrl}/Payment`);
    expect(retryPaymentReq.request.method).toBe('POST');
    expect(retryPaymentReq.request.body.OrderId).toBe(55);
    retryPaymentReq.flush({ message: 'Payment created successfully.' });

    expect(component.createdOrderId()).toBeNull();
    expect(component.paymentFailed()).toBe(false);
    expect(sessionStorage.getItem('quickeats_pending_payment_order_id')).toBeNull();
  });

  it('updates selected payment method and processing state reactively under zoneless change detection', async () => {
    component.isOnlinePaymentAvailable = true;
    await fixture.whenStable();

    const cardRadio = fixture.nativeElement.querySelector('input[type="radio"][value="Card"]') as HTMLInputElement;
    cardRadio.click();
    await fixture.whenStable();

    expect(component.paymentMethod()).toBe('Card');
    const selectedMethodEl = fixture.nativeElement.querySelector('.selected-method strong') as HTMLElement;
    expect(selectedMethodEl.textContent?.trim()).toBe('Card');

    component.payNow();
    await fixture.whenStable();

    expect(component.isProcessing()).toBe(true);
    const payBtn = fixture.nativeElement.querySelector('.pay-btn') as HTMLButtonElement;
    expect(payBtn.disabled).toBe(true);
    expect(payBtn.textContent).toContain('Processing...');

    const orderReq = httpMock.expectOne(`${environment.apiUrl}/Order`);
    orderReq.flush({ message: 'Failed' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(component.isProcessing()).toBe(false);
    expect(payBtn.disabled).toBe(false);
  });

  it('restores and retries failed order after refresh without creating a new order', async () => {
    checkoutData.cartItems = [];
    checkoutData.setPendingOrderId(77);
    checkoutData.createdOrderId = null;

    const refreshedFixture = TestBed.createComponent(PaymentComponent);
    const refreshedComponent = refreshedFixture.componentInstance;
    refreshedFixture.detectChanges();

    expect(refreshedComponent.isLoadingOrder()).toBe(true);
    expect(refreshedFixture.nativeElement.textContent).toContain('Verifying order #77 payment status');

    const orderReq = httpMock.expectOne(`${environment.apiUrl}/Order/77`);
    orderReq.flush({
      id: 77,
      userId: 1,
      customerName: 'Customer',
      restaurantId: 10,
      restaurantName: 'Pizza Place',
      deliveryAddress: '123 Main',
      phoneNumber: '9876543210',
      paymentMethod: 'UPI',
      totalAmount: 420,
      status: 'Pending',
      paymentStatus: 'Failed',
      createdAt: new Date(),
      items: []
    });

    const paymentLookupReq = httpMock.expectOne(`${environment.apiUrl}/Payment/order/77`);
    paymentLookupReq.flush({
      id: 5,
      orderId: 77,
      amount: 420,
      paymentMethod: 'UPI',
      paymentStatus: 'Failed',
      paidAt: new Date()
    });

    expect(refreshedComponent.createdOrderId()).toBe(77);
    expect(refreshedComponent.amount()).toBe(420);
    expect(refreshedComponent.isRestoredFromServer()).toBe(true);

    await refreshedFixture.whenStable();
    const domText = refreshedFixture.nativeElement.textContent as string;
    expect(domText).toContain('#77');
    expect(domText).toContain('420');
    expect(domText).toContain('Retry Payment');

    refreshedComponent.payNow();
    httpMock.expectNone(`${environment.apiUrl}/Order`);

    const retryReq = httpMock.expectOne(`${environment.apiUrl}/Payment`);
    expect(retryReq.request.body.OrderId).toBe(77);
    retryReq.flush({ message: 'Payment created successfully.' });

    expect(refreshedComponent.createdOrderId()).toBeNull();
    expect(sessionStorage.getItem('quickeats_pending_payment_order_id')).toBeNull();
  });

  it('clears stored retry state when restored order is cancelled', () => {
    checkoutData.cartItems = [];
    checkoutData.setPendingOrderId(78);
    checkoutData.createdOrderId = null;

    const refreshedFixture = TestBed.createComponent(PaymentComponent);
    refreshedFixture.detectChanges();

    httpMock.expectOne(`${environment.apiUrl}/Order/78`).flush({
      id: 78,
      status: 'Cancelled',
      totalAmount: 100,
      paymentMethod: 'UPI'
    });
    expect(sessionStorage.getItem('quickeats_pending_payment_order_id')).toBeNull();
  });

  it('clears stored retry state when restored order is already paid', () => {
    checkoutData.cartItems = [];
    checkoutData.setPendingOrderId(79);
    checkoutData.createdOrderId = null;

    const refreshedFixture = TestBed.createComponent(PaymentComponent);
    refreshedFixture.detectChanges();

    httpMock.expectOne(`${environment.apiUrl}/Order/79`).flush({
      id: 79,
      status: 'Pending',
      totalAmount: 100,
      paymentMethod: 'UPI'
    });
    httpMock.expectOne(`${environment.apiUrl}/Payment/order/79`).flush({
      id: 9,
      orderId: 79,
      amount: 100,
      paymentMethod: 'UPI',
      paymentStatus: 'Success',
      paidAt: new Date()
    });
    expect(sessionStorage.getItem('quickeats_pending_payment_order_id')).toBeNull();
  });

  it('clears stored retry state when restored order fails ownership check (403)', () => {
    checkoutData.cartItems = [];
    checkoutData.setPendingOrderId(80);
    checkoutData.createdOrderId = null;

    const refreshedFixture = TestBed.createComponent(PaymentComponent);
    refreshedFixture.detectChanges();

    httpMock.expectOne(`${environment.apiUrl}/Order/80`).flush(
      { message: 'Forbidden' },
      { status: 403, statusText: 'Forbidden' }
    );
    expect(sessionStorage.getItem('quickeats_pending_payment_order_id')).toBeNull();
  });

  it('blocks non-COD checkout in Production mode when online payment is unavailable', () => {
    component.isOnlinePaymentAvailable = false;
    component.paymentMethod.set('UPI');

    component.payNow();

    httpMock.expectNone(`${environment.apiUrl}/Order`);
    httpMock.expectNone(`${environment.apiUrl}/Payment`);
    expect(component.paymentMethod()).toBe('Cash On Delivery');
    expect(component.isProcessing()).toBe(false);
  });
});

