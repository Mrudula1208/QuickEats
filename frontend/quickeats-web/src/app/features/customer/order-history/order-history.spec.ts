import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { CartService } from '../../../core/services/cart.service';
import { OrderHistoryComponent } from './order-history';
import { environment } from '../../../../environments/environment';

describe('OrderHistoryComponent', () => {
  let component: OrderHistoryComponent;
  let fixture: ComponentFixture<OrderHistoryComponent>;
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [OrderHistoryComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'login', component: OrderHistoryComponent }]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    fixture = TestBed.createComponent(OrderHistoryComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('should create and avoid requesting user #1 orders when userId is missing', () => {
    expect(component).toBeTruthy();
    httpMock.expectNone(`${environment.apiUrl}/Order/user/1`);
    expect(component.loadError()).toBeTruthy();
    expect(component.isLoading()).toBe(false);
  });

  it('loads orders only when a valid positive numeric userId exists', () => {
    localStorage.setItem('userId', '42');
    component.loadOrders();

    const req = httpMock.expectOne(`${environment.apiUrl}/Order/user/42`);
    req.flush([]);
    expect(component.isLoading()).toBe(false);
    expect(component.loadError()).toBeNull();
  });

  it('redirects to /login and skips API request when userId is invalid', () => {
    localStorage.setItem('userId', 'invalid');
    let navigatedTo: unknown[] = [];
    router.navigate = ((commands: unknown[]) => {
      navigatedTo = commands;
      return Promise.resolve(true);
    }) as typeof router.navigate;

    component.loadOrders();

    httpMock.expectNone(r => r.url.includes('/Order/user/'));
    expect(navigatedTo).toEqual(['/login']);
  });

  it('filters orders by status, handles empty/error retry states, and reorders non-cancelled items into CartService', async () => {
    localStorage.setItem('userId', '42');
    component.loadOrders();

    // Error state triggers cleanly and retry succeeds
    httpMock.expectOne(`${environment.apiUrl}/Order/user/42`).flush(
      { message: 'Server error' },
      { status: 500, statusText: 'Server Error' }
    );
    await fixture.whenStable();
    expect(component.loadError()).toBeTruthy();

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/Order/user/42`).flush([
      {
        id: 1,
        userId: 42,
        customerName: 'Asha',
        restaurantId: 10,
        restaurantName: 'Spice House',
        deliveryAddress: 'BTM',
        phoneNumber: '9888888888',
        paymentMethod: 'UPI',
        totalAmount: 450,
        status: 'Delivered',
        paymentStatus: 'Success',
        createdAt: '2026-06-02T10:00:00Z',
        items: [{ menuItemId: 101, name: 'Biryani', quantity: 2, unitPrice: 225, totalPrice: 450 }]
      },
      {
        id: 2,
        userId: 42,
        customerName: 'Asha',
        restaurantId: 10,
        restaurantName: 'Spice House',
        deliveryAddress: 'BTM',
        phoneNumber: '9888888888',
        paymentMethod: 'COD',
        totalAmount: 200,
        status: 'Cancelled',
        paymentStatus: 'Failed',
        createdAt: '2026-06-01T10:00:00Z',
        items: [{ menuItemId: 102, name: 'Tea', quantity: 1, unitPrice: 200, totalPrice: 200 }]
      }
    ]);
    httpMock.expectOne(`${environment.apiUrl}/Restaurant/10`).flush({ id: 10, imageUrl: '/uploads/restaurants/r10.png' });

    await fixture.whenStable();

    expect(component.orders().length).toBe(2);
    component.applyFilter('delivered');
    expect(component.filteredOrders().length).toBe(1);
    component.applyFilter('active');
    expect(component.filteredOrders().length).toBe(0);
    component.applyFilter('cancelled');
    expect(component.filteredOrders().length).toBe(1);

    // Cancelled order cannot be reordered
    component.reorder(component.filteredOrders()[0]);
    httpMock.expectNone(`${environment.apiUrl}/Menu/102`);

    // Valid reorder populates CartService and navigates to /cart
    const cartService = TestBed.inject(CartService);
    let navigatedTo: unknown[] = [];
    router.navigate = ((commands: unknown[]) => {
      navigatedTo = commands;
      return Promise.resolve(true);
    }) as typeof router.navigate;

    component.applyFilter('delivered');
    component.reorder(component.filteredOrders()[0]);

    httpMock.expectOne(`${environment.apiUrl}/Menu/101`).flush({
      id: 101,
      restaurantId: 10,
      name: 'Biryani',
      description: '',
      price: 225,
      imageUrl: '',
      isAvailable: true,
      category: 'Biryani',
      isVeg: false,
      isBestseller: true,
      discountPercent: 0
    });

    expect(cartService.cartItems()[0].quantity).toBe(2);
    expect(navigatedTo).toEqual(['/cart']);
  });
});
