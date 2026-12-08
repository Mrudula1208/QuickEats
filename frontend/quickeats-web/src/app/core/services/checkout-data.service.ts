import { Injectable } from '@angular/core';
import { CartItem } from '../models/cart-item.model';

@Injectable({
  providedIn: 'root'
})
export class CheckoutDataService {

  address = '';

  phone = '';

  cartItems: CartItem[] = [];

  total = 0;

  // Bill breakdown for Payment page.
  foodTotal = 0;

  gstAmount = 0;

  deliveryFee = 0;

  platformFee = 0;

  couponDiscount = 0;

  couponCode = '';

  paymentMethod = 'Cash On Delivery';

  createdOrderId: number | null = null;

  private readonly pendingOrderStorageKey = 'quickeats_pending_payment_order_id';

  setPendingOrderId(orderId: number | null): void {
    this.createdOrderId = orderId;
    if (typeof sessionStorage === 'undefined') {
      return;
    }
    if (orderId !== null && Number.isInteger(orderId) && orderId > 0) {
      sessionStorage.setItem(this.pendingOrderStorageKey, String(orderId));
    } else {
      sessionStorage.removeItem(this.pendingOrderStorageKey);
    }
  }

  getPendingOrderId(): number | null {
    if (this.createdOrderId !== null) {
      return this.createdOrderId;
    }
    if (typeof sessionStorage === 'undefined') {
      return null;
    }
    const raw = sessionStorage.getItem(this.pendingOrderStorageKey);
    if (!raw) {
      return null;
    }
    const parsed = Number(raw);
    return Number.isInteger(parsed) && parsed > 0 ? parsed : null;
  }

  reset(): void {
    this.address = '';
    this.phone = '';
    this.cartItems = [];
    this.total = 0;
    this.foodTotal = 0;
    this.gstAmount = 0;
    this.deliveryFee = 0;
    this.platformFee = 0;
    this.couponDiscount = 0;
    this.couponCode = '';
    this.paymentMethod = 'Cash On Delivery';
    this.setPendingOrderId(null);
  }

}
