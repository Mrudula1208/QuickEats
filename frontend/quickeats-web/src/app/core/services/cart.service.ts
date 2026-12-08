import { Injectable, signal } from '@angular/core';
import { CartItem } from '../models/cart-item.model';
import { MenuItem } from '../models/menu.model';
import { CouponService } from './coupon.service';
import { CouponModel } from '../models/coupon.model';
import { Observable, of } from 'rxjs';
import { map, catchError } from 'rxjs/operators';

@Injectable({
  providedIn: 'root'
})
export class CartService {

  // Stores all cart items.
  cartItems = signal<CartItem[]>([]);

  // Applied coupon code.
  couponCode = signal<string>('');

  // Applied coupon details.
  appliedCoupon = signal<CouponModel | null>(null);

  // Delivery charge from the restaurant (default 40).
  deliveryCharge = signal<number>(40);

  // Free delivery threshold per restaurant.
  freeDeliveryThreshold = signal<number>(500);

  // Minimum order amount per restaurant.
  minimumOrder = signal<number>(0);

  constructor(
    private couponService: CouponService
  ) { }

  // Set restaurant delivery settings.
  setDeliverySettings(charge: number, freeThreshold: number, minOrder: number): void {
    this.deliveryCharge.set(charge);
    this.freeDeliveryThreshold.set(freeThreshold);
    this.minimumOrder.set(minOrder);
  }

  // Check if cart meets minimum order.
  isBelowMinimumOrder(): boolean {
    return this.getFoodTotal() < this.minimumOrder() && this.minimumOrder() > 0;
  }

  // Add food into cart. Returns false if cart already holds items from another restaurant.
  addToCart(menu: MenuItem): boolean {

    // Copy current cart items.
    const items = [...this.cartItems()];

    if (items.length > 0 && items[0].menu.restaurantId !== menu.restaurantId) {
      return false;
    }

    // Find if item already exists.
    const existingItem = items.find(x => x.menu.id === menu.id);

    if (existingItem) {

      // Increase quantity.
      existingItem.quantity++;

    }
    else {

      // Add new item.
      items.push({

        menu: menu,

        quantity: 1

      });

    }

    // Update Signal.
    this.cartItems.set(items);

    return true;

  }

  // Remove item from cart.
  removeItem(menuId: number): void {

    this.cartItems.set(

      this.cartItems().filter(x => x.menu.id !== menuId)

    );

    this.revalidateAppliedCoupon();

  }

  // Increase quantity.
  increaseQuantity(menuId: number): void {

    const items = [...this.cartItems()];

    const item = items.find(x => x.menu.id === menuId);

    if (item) {

      item.quantity++;

    }

    this.cartItems.set(items);

    this.revalidateAppliedCoupon();

  }

  // Decrease quantity.
  decreaseQuantity(menuId: number): void {

    const items = [...this.cartItems()];

    const item = items.find(x => x.menu.id === menuId);

    if (!item) return;

    if (item.quantity > 1) {

      item.quantity--;

    }
    else {

      this.removeItem(menuId);

      return;

    }

    this.cartItems.set(items);

    this.revalidateAppliedCoupon();

  }

  // Revalidates any currently applied coupon against updated cart totals.
  // Returns true if an applied coupon was cleared because it no longer qualifies.
  revalidateAppliedCoupon(): boolean {
    const coupon = this.appliedCoupon();
    if (!coupon) {
      return false;
    }

    const foodTotal = this.getFoodTotal();
    if (foodTotal <= 0 || foodTotal < coupon.minimumOrderAmount || coupon.discountAmount >= foodTotal) {
      this.removeCoupon();
      return true;
    }

    return false;
  }

  // Empty the whole cart.
  clearCart(): void {

    this.cartItems.set([]);

    this.couponCode.set('');

    this.appliedCoupon.set(null);

  }

  // =============================================
  // Bill Calculations
  // =============================================

  // Food total (before taxes and fees).
  getSubTotal(): number {

    return this.cartItems().reduce(

      (total, item) => total + (item.menu.price * item.quantity),

      0

    );

  }

  // Discounted food total after menu discounts (per-item unit price rounded to 2 decimals to match backend).
  getFoodTotal(): number {

    return Math.round(this.cartItems().reduce(

      (total, item) => {

        const discountPercent = item.menu.discountPercent || 0;

        const rawUnitPrice = discountPercent > 0
          ? item.menu.price * (1 - discountPercent / 100)
          : item.menu.price;

        const roundedUnitPrice = Math.round(rawUnitPrice * 100) / 100;

        return total + (roundedUnitPrice * item.quantity);

      },

      0

    ) * 100) / 100;

  }

  // GST = 5% (rounded to 2 decimals to match backend calculation).
  getGstAmount(): number {

    return Math.round(this.getFoodTotal() * 0.05 * 100) / 100;

  }

  // Platform fee is always ₹10.
  getPlatformFee(): number {

    return 10;

  }

  // Delivery fee: free if food total >= threshold, otherwise restaurant's charge.
  getDeliveryFee(): number {

    return this.getFoodTotal() >= this.freeDeliveryThreshold() ? 0 : this.deliveryCharge();

  }

  // Coupon discount.
  getCouponDiscount(): number {

    const coupon = this.appliedCoupon();

    if (!coupon) return 0;

    return coupon.discountAmount;

  }

  // Get the applied coupon code.
  getCouponCode(): string {

    return this.couponCode();

  }

  // Grand total = food + gst + platform + delivery - coupon.
  getGrandTotal(): number {

    const total = this.getFoodTotal() +

      this.getGstAmount() +

      this.getPlatformFee() +

      this.getDeliveryFee() -

      this.getCouponDiscount();

    // Ensure total never goes below zero.
    return total < 0 ? 0 : total;

  }

  // Apply a coupon code.
  // Checks the coupon with the Backend.
  // Returns empty string on success, error message on failure.
  applyCoupon(code: string): Observable<string> {

    if (!code || code.trim() === '') {

      return of('Please enter a coupon code.');

    }

    return this.couponService
      .getCouponByCode(code)
      .pipe(
        map((coupon) => {

          if (!coupon.isActive) {

            return 'This coupon is no longer active.';

          }

          const expiryMs = this.parseUtcDateMs(coupon.expiryDate);

          if (expiryMs <= Date.now()) {

            return 'This coupon has expired.';

          }

          if (this.getFoodTotal() < coupon.minimumOrderAmount) {

            return `Minimum order of ₹${coupon.minimumOrderAmount} required. Your cart total is ₹${this.getFoodTotal().toFixed(2)}.`;

          }

          if (coupon.discountAmount >= this.getFoodTotal()) {

            return 'Discount cannot be greater than or equal to the cart total.';

          }

          this.couponCode.set(coupon.couponCode);

          this.appliedCoupon.set(coupon);

          return '';

        }),
        catchError(() => {

          return of('Invalid coupon code. Please check and try again.');

        })
      );

  }

  // Remove the applied coupon.
  removeCoupon(): void {

    this.couponCode.set('');

    this.appliedCoupon.set(null);

  }

  private parseUtcDateMs(value: Date | string): number {
    if (value instanceof Date) {
      return value.getTime();
    }
    const trimmed = String(value).trim();
    const hasZone = /([zZ]|[+-]\d{2}:?\d{2})$/.test(trimmed);
    return new Date(hasZone ? trimmed : `${trimmed}Z`).getTime();
  }

}
