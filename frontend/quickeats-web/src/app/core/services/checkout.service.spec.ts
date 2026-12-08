import { TestBed } from '@angular/core/testing';
import { CheckoutService } from './checkout.service';

describe('CheckoutService', () => {
  let service: CheckoutService;

  beforeEach(() => {
    TestBed.configureTestingModule({});
    service = TestBed.inject(CheckoutService);
    service.clearCheckout();
  });

  it('saves, retrieves, and clears checkoutDetails signal cleanly', () => {
    expect(service.getCheckoutDetails()).toBeNull();

    const payload = {
      deliveryAddress: '42 Linking Road, Mumbai',
      landmark: 'Near Station',
      phoneNumber: '9876543210',
      deliveryInstruction: 'Leave at door',
      paymentMethod: 'Cash On Delivery',
      couponCode: 'SAVE50',
      subTotal: 300,
      gstAmount: 15,
      deliveryCharge: 40,
      platformFee: 10,
      discountAmount: 50,
      grandTotal: 315,
      rewardPoints: 3
    };

    service.saveCheckoutDetails(payload);
    expect(service.getCheckoutDetails()).toEqual(payload);
    expect(service.checkoutDetails()).toEqual(payload);

    service.clearCheckout();
    expect(service.getCheckoutDetails()).toBeNull();
    expect(service.checkoutDetails()).toBeNull();
  });
});
