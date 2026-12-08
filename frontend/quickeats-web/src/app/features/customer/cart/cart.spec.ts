import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { CartComponent } from './cart';
import { CartService } from '../../../core/services/cart.service';
import { environment } from '../../../../environments/environment';

describe('CartComponent', () => {
  let component: CartComponent;
  let fixture: ComponentFixture<CartComponent>;
  let httpMock: HttpTestingController;
  let cartService: CartService;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [CartComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    cartService = TestBed.inject(CartService);
    cartService.clearCart();

    fixture = TestBed.createComponent(CartComponent);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  afterEach(() => {
    cartService.clearCart();
    httpMock.verify();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('updates zoneless template signals when restaurant info loads asynchronously', async () => {
    cartService.addToCart({
      id: 1,
      restaurantId: 10,
      name: 'Margherita',
      description: 'Classic pizza',
      price: 250,
      imageUrl: '',
      isAvailable: true,
      category: 'Pizza',
      isVeg: true,
      isBestseller: false,
      discountPercent: 0
    });

    const loadedFixture = TestBed.createComponent(CartComponent);
    const loadedComponent = loadedFixture.componentInstance;

    const req = httpMock.expectOne(`${environment.apiUrl}/Restaurant/10`);
    req.flush({
      id: 10,
      name: 'Napoli Kitchen',
      description: '',
      address: 'MG Road',
      phoneNumber: '9876543210',
      imageUrl: '',
      isActive: true,
      openingTime: '09:00',
      closingTime: '22:00',
      isOpenNow: true,
      createdAt: '',
      deliveryCharge: 35,
      minimumOrder: 150
    });

    await loadedFixture.whenStable();

    expect(loadedComponent.isLoadingRestaurant()).toBe(false);
    expect(loadedComponent.restaurantName()).toBe('Napoli Kitchen');
    expect(loadedComponent.minimumOrder()).toBe(150);
    expect(loadedFixture.nativeElement.textContent).toContain('Napoli Kitchen');
    expect(loadedFixture.nativeElement.textContent).toContain('Min. order ₹150');
  });

  it('shows coupon validation message on async error and clears input on valid coupon', async () => {
    cartService.addToCart({
      id: 1,
      restaurantId: 10,
      name: 'Pasta',
      description: '',
      price: 400,
      imageUrl: '',
      isAvailable: true,
      category: 'Italian',
      isVeg: true,
      isBestseller: false,
      discountPercent: 0
    });

    component.couponInput.set('BADCODE');
    component.applyCoupon();

    const failReq = httpMock.expectOne(`${environment.apiUrl}/Coupon/BADCODE`);
    failReq.flush({ message: 'Not found' }, { status: 404, statusText: 'Not Found' });

    await fixture.whenStable();
    expect(component.isApplyingCoupon()).toBe(false);
    expect(component.couponMessage()).toBe('Invalid coupon code. Please check and try again.');
    expect(fixture.nativeElement.textContent).toContain('Invalid coupon code. Please check and try again.');

    component.couponInput.set('SAVE50');
    component.applyCoupon();

    const validReq = httpMock.expectOne(`${environment.apiUrl}/Coupon/SAVE50`);
    validReq.flush({
      couponId: 1,
      couponCode: 'SAVE50',
      discountAmount: 50,
      minimumOrderAmount: 200,
      expiryDate: new Date(Date.now() + 86400000).toISOString(),
      isActive: true
    });

    await fixture.whenStable();
    expect(component.isApplyingCoupon()).toBe(false);
    expect(component.couponMessage()).toBe('');
    expect(component.couponInput()).toBe('');
    expect(fixture.nativeElement.textContent).toContain('SAVE50');
    expect(fixture.nativeElement.textContent).toContain('-₹50');
  });
});
