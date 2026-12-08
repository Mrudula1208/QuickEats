import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { CartService } from './cart.service';
import { MenuItem } from '../models/menu.model';
import { environment } from '../../../environments/environment';

describe('CartService', () => {
  let service: CartService;
  let httpMock: HttpTestingController;

  const makeItem = (overrides: Partial<MenuItem> = {}): MenuItem => ({
    id: 1,
    restaurantId: 10,
    name: 'Paneer Tikka',
    description: 'Grilled cottage cheese',
    price: 200,
    imageUrl: '',
    isAvailable: true,
    category: 'Starters',
    isVeg: true,
    isBestseller: false,
    discountPercent: 0,
    ...overrides
  });

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(CartService);
    httpMock = TestBed.inject(HttpTestingController);
    service.clearCart();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('prevents adding items from a different restaurant into the same cart', () => {
    const firstAdded = service.addToCart(makeItem({ id: 1, restaurantId: 10 }));
    const secondAdded = service.addToCart(makeItem({ id: 2, restaurantId: 20 }));

    expect(firstAdded).toBe(true);
    expect(secondAdded).toBe(false);
    expect(service.cartItems().length).toBe(1);
    expect(service.cartItems()[0].menu.restaurantId).toBe(10);
  });

  it('rounds 5% GST to 2 decimals and computes grand total with platform and delivery fees', () => {
    service.setDeliverySettings(40, 500, 0);
    service.addToCart(makeItem({ id: 1, restaurantId: 10, price: 99, discountPercent: 0 }));

    // Food = 99, GST = round(99 * 0.05) = 4.95, Platform = 10, Delivery = 40 => Total = 153.95
    expect(service.getFoodTotal()).toBe(99);
    expect(service.getGstAmount()).toBe(4.95);
    expect(service.getGrandTotal()).toBe(153.95);
  });

  it('clears applied coupon when decreasing quantity or removing items drops cart below minimum order', () => {
    service.addToCart(makeItem({ id: 1, restaurantId: 10, price: 200 }));
    service.increaseQuantity(1); // Food total = 400
    service.couponCode.set('SAVE50');
    service.appliedCoupon.set({
      couponId: 1,
      couponCode: 'SAVE50',
      description: 'Flat 50 off',
      minimumOrderAmount: 300,
      discountAmount: 50,
      expiryDate: new Date(Date.now() + 86400000),
      isActive: true
    });

    service.decreaseQuantity(1); // Drops to 200 < 300

    expect(service.getCouponCode()).toBe('');
    expect(service.appliedCoupon()).toBeNull();
    expect(service.getCouponDiscount()).toBe(0);

    service.increaseQuantity(1); // Back to 400
    service.couponCode.set('SAVE50');
    service.appliedCoupon.set({
      couponId: 1,
      couponCode: 'SAVE50',
      description: 'Flat 50 off',
      minimumOrderAmount: 300,
      discountAmount: 50,
      expiryDate: new Date(Date.now() + 86400000),
      isActive: true
    });

    service.removeItem(1); // Drops to 0
    expect(service.getCouponCode()).toBe('');
    expect(service.appliedCoupon()).toBeNull();
  });

  it('treats timezone-less coupon expiry strings as UTC', () => {
    service.addToCart(makeItem({ id: 1, restaurantId: 10, price: 300 }));

    let resultMsg = '';
    service.applyCoupon('PASTUTC').subscribe(msg => {
      resultMsg = msg;
    });

    const pastIsoWithoutZ = new Date(Date.now() - 60000).toISOString().replace('Z', '');
    const req = httpMock.expectOne(`${environment.apiUrl}/Coupon/PASTUTC`);
    req.flush({
      couponId: 2,
      couponCode: 'PASTUTC',
      description: 'Expired',
      minimumOrderAmount: 100,
      discountAmount: 20,
      expiryDate: pastIsoWithoutZ,
      isActive: true
    });

    expect(resultMsg).toBe('This coupon has expired.');
    expect(service.appliedCoupon()).toBeNull();
  });

  it('rounds discounted unit prices to 2 decimals per item consistently with backend', () => {
    service.setDeliverySettings(40, 500, 0);
    // 99.99 with 10% discount => raw unit 89.991 -> rounded unit 89.99 -> x5 = 449.95
    service.addToCart(makeItem({ id: 301, restaurantId: 10, price: 99.99, discountPercent: 10 }));
    for (let i = 0; i < 4; i++) {
      service.increaseQuantity(301);
    }

    expect(service.getFoodTotal()).toBe(449.95);
    expect(service.getGstAmount()).toBe(22.5);
    expect(service.getGrandTotal()).toBe(522.45);
  });
});
