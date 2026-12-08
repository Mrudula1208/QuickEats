import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { CheckoutComponent } from './checkout';
import { CartService } from '../../../core/services/cart.service';
import { CheckoutDataService } from '../../../core/services/checkout-data.service';
import { CheckoutService } from '../../../core/services/checkout.service';
import { environment } from '../../../../environments/environment';

describe('CheckoutComponent', () => {
  let component: CheckoutComponent;
  let fixture: ComponentFixture<CheckoutComponent>;
  let httpMock: HttpTestingController;
  let cartService: CartService;
  let checkoutData: CheckoutDataService;
  let checkoutService: CheckoutService;
  let router: Router;

  const flushInitialAddresses = (addresses: any[] = []) => {
    httpMock.expectOne(`${environment.apiUrl}/SavedAddress`).flush(addresses);
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [CheckoutComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'payment', component: CheckoutComponent }]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    cartService = TestBed.inject(CartService);
    checkoutData = TestBed.inject(CheckoutDataService);
    checkoutService = TestBed.inject(CheckoutService);
    router = TestBed.inject(Router);
    cartService.clearCart();
    checkoutData.reset();
    checkoutService.clearCheckout();

    fixture = TestBed.createComponent(CheckoutComponent);
    component = fixture.componentInstance;
    flushInitialAddresses();
    await fixture.whenStable();
  });

  afterEach(() => {
    cartService.clearCart();
    checkoutData.reset();
    checkoutService.clearCheckout();
    httpMock.verify();
  });

  it('loads saved addresses and auto-selects the default address', async () => {
    cartService.addToCart({
      id: 1,
      restaurantId: 10,
      name: 'Burger',
      description: '',
      price: 200,
      imageUrl: '',
      isAvailable: true,
      category: 'Burgers',
      isVeg: true,
      isBestseller: false,
      discountPercent: 0
    });

    const newFixture = TestBed.createComponent(CheckoutComponent);
    const newComponent = newFixture.componentInstance;

    httpMock.expectOne(`${environment.apiUrl}/Restaurant/10`).flush({
      id: 10,
      name: 'Burger Shack',
      deliveryCharge: 30,
      minimumOrder: 150
    });
    httpMock.expectOne(`${environment.apiUrl}/SavedAddress`).flush([
      {
        addressId: 7,
        customerName: 'Asha',
        phoneNumber: '9876543210',
        houseNumber: '42B',
        area: 'Linking Rd',
        landmark: 'Near Mall',
        city: 'Mumbai',
        state: 'MH',
        pincode: '400050',
        addressType: 'Home',
        isDefault: true
      }
    ]);

    await newFixture.whenStable();

    expect(newComponent.savedAddresses().length).toBe(1);
    expect(newComponent.selectedAddressId).toBe(7);
    expect(newComponent.customerCheckout.deliveryAddress).toContain('42B, Linking Rd, Mumbai');
    expect(newComponent.customerCheckout.phoneNumber).toBe('9876543210');
  });

  it('validates address, phone, and minimum order before checkout submission', () => {
    cartService.setDeliverySettings(40, 500, 300);
    cartService.addToCart({
      id: 1,
      restaurantId: 10,
      name: 'Snack',
      description: 'Light bite',
      price: 100,
      imageUrl: '',
      isAvailable: true,
      category: 'Starters',
      isVeg: true,
      isBestseller: false,
      discountPercent: 0
    });

    component.customerCheckout.deliveryAddress = 'abc';
    component.customerCheckout.phoneNumber = '123';

    component.placeOrder();

    expect(component.errors['minimumOrder']).toContain('₹300');
    expect(component.errors['deliveryAddress']).toBeTruthy();
    expect(component.errors['phoneNumber']).toBeTruthy();
    expect(checkoutService.getCheckoutDetails()).toBeNull();
  });

  it('never allows grandTotal to become negative when coupon exceeds subtotal and fees', () => {
    component.cartService.setDeliverySettings(0, 500, 0);
    component.cartService.addToCart({
      id: 1,
      restaurantId: 10,
      name: 'Snack',
      description: 'Light bite',
      price: 20,
      imageUrl: '',
      isAvailable: true,
      category: 'Starters',
      isVeg: true,
      isBestseller: false,
      discountPercent: 0
    });
    component.cartService.getCouponDiscount = () => 200;

    component.calculateBill();

    expect(component.customerCheckout.grandTotal).toBe(0);
  });

  it('persists checkout state with coupon discount and navigates to /payment', () => {
    cartService.setDeliverySettings(30, 500, 100);
    cartService.addToCart({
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
    });
    cartService.couponCode.set('SAVE50');
    cartService.appliedCoupon.set({
      couponId: 1,
      couponCode: 'SAVE50',
      description: '50 off',
      minimumOrderAmount: 200,
      discountAmount: 50,
      expiryDate: new Date(Date.now() + 86400000),
      isActive: true
    });

    component.customerCheckout.deliveryAddress = '21 MG Road, Indiranagar';
    component.customerCheckout.landmark = 'Near Metro';
    component.customerCheckout.phoneNumber = '9876543210';
    component.customerCheckout.paymentMethod = 'Cash On Delivery';

    let navigatedTo: unknown[] = [];
    router.navigate = ((commands: unknown[]) => {
      navigatedTo = commands;
      return Promise.resolve(true);
    }) as typeof router.navigate;

    component.placeOrder();

    // Food 300 + GST 15 + Delivery 30 + Platform 10 - Coupon 50 = 305
    expect(checkoutService.getCheckoutDetails()?.grandTotal).toBe(305);
    expect(checkoutData.total).toBe(305);
    expect(checkoutData.couponCode).toBe('SAVE50');
    expect(checkoutData.address).toBe('21 MG Road, Indiranagar, Near Metro');
    expect(checkoutData.phone).toBe('9876543210');
    expect(navigatedTo).toEqual(['/payment']);
  });
});
