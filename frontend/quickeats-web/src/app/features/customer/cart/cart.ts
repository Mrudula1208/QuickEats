// Import Component decorator.
import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { CartService } from '../../../core/services/cart.service';
import { CartItem } from '../../../core/models/cart-item.model';
import { RestaurantService } from '../../../core/services/restaurant.service';
import { AuthService } from '../../../core/services/auth.service';
import { ImageUrlPipe } from '../../../shared/pipes/image-url.pipe';

@Component({
  selector: 'app-cart',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, ImageUrlPipe],

  templateUrl: './cart.html',

  styleUrl: './cart.scss'

})

export class CartComponent {

  cartItems = signal<CartItem[]>([]);

  // Restaurant name of the current order.
  restaurantName = signal('');

  // Restaurant delivery settings.
  deliveryCharge = signal(0);
  minimumOrder = signal(0);

  // Coupon code typed by the customer.
  couponInput = signal('');

  // Message after applying a coupon.
  couponMessage = signal('');

  // Loading and error states for restaurant info.
  isLoadingRestaurant = signal(true);
  restaurantLoadError = signal<string | null>(null);

  // Applied coupon code (used to disable input while one is applied).
  isApplyingCoupon = signal(false);

  constructor(
    private cartService: CartService,
    private restaurantService: RestaurantService,
    private authService: AuthService,
    private router: Router
  ) {

    this.cartItems = this.cartService.cartItems;

    this.loadRestaurantName();

  }

  // Load the restaurant name from the first cart item.
  loadRestaurantName(): void {

    const firstItem = this.cartItems()[0];

    if (!firstItem) {
      this.isLoadingRestaurant.set(false);
      return;
    }

    this.isLoadingRestaurant.set(true);
    this.restaurantLoadError.set(null);

    this.restaurantService
      .getRestaurantById(firstItem.menu.restaurantId)
      .subscribe({

        next: (data) => {

          this.restaurantName.set(data.name);
          this.deliveryCharge.set(data.deliveryCharge);
          this.minimumOrder.set(data.minimumOrder);

          // Pass delivery settings to CartService.
          this.cartService.setDeliverySettings(
            data.deliveryCharge,
            500,
            data.minimumOrder
          );

          this.isLoadingRestaurant.set(false);

        },

        error: () => {
          this.isLoadingRestaurant.set(false);
          this.restaurantLoadError.set('Could not load the restaurant details. Delivery charges may not be accurate.');
        }

      });

  }

  increaseQuantity(menuId: number): void {
    this.cartService.increaseQuantity(menuId);
  }

  decreaseQuantity(menuId: number): void {
    const hadCoupon = !!this.cartService.getCouponCode();
    this.cartService.decreaseQuantity(menuId);
    if (hadCoupon && !this.cartService.getCouponCode()) {
      this.couponMessage.set('Applied coupon was removed because the order total no longer meets its requirements.');
    }
  }

  removeItem(menuId: number): void {
    const hadCoupon = !!this.cartService.getCouponCode();
    this.cartService.removeItem(menuId);
    if (hadCoupon && !this.cartService.getCouponCode()) {
      this.couponMessage.set('Applied coupon was removed because the order total no longer meets its requirements.');
    }
  }

  // Empty the whole cart.
  emptyCart(): void {
    this.cartService.clearCart();
    this.restaurantName.set('');
  }

  // Apply the coupon code.
  applyCoupon(): void {

    const code = this.couponInput().trim();
    if (!code) {
      this.couponMessage.set('Please enter a coupon code.');
      return;
    }

    this.isApplyingCoupon.set(true);
    this.couponMessage.set('');

    this.cartService
      .applyCoupon(code)
      .subscribe({
        next: (errorMsg) => {

          this.isApplyingCoupon.set(false);

          if (errorMsg === '') {

            this.couponMessage.set('');
            this.couponInput.set('');

          }
          else {

            this.couponMessage.set(errorMsg);

          }

        },
        error: () => {

          this.isApplyingCoupon.set(false);
          this.couponMessage.set('Coupon not available.');

        }
      });

  }

  // Remove the applied coupon.
  removeCoupon(): void {

    this.cartService.removeCoupon();
    this.couponMessage.set('');

  }

  // Get the applied coupon code.
  getCouponCode(): string {

    return this.cartService.getCouponCode();

  }

  // Bill values from CartService.
  getSubTotal(): number { return this.cartService.getSubTotal(); }
  getFoodTotal(): number { return this.cartService.getFoodTotal(); }
  getGstAmount(): number { return this.cartService.getGstAmount(); }
  getPlatformFee(): number { return this.cartService.getPlatformFee(); }
  getDeliveryFee(): number { return this.cartService.getDeliveryFee(); }
  getCouponDiscount(): number { return this.cartService.getCouponDiscount(); }
  getGrandTotal(): number { return this.cartService.getGrandTotal(); }
  isBelowMinimumOrder(): boolean { return this.cartService.isBelowMinimumOrder(); }

  // Open the Checkout page.
  // If the customer is not logged in, redirect to Login
  // (Checkout requires authentication).
  goToCheckout(): void {

    if (!this.authService.isLoggedIn()) {

      this.router.navigate(['/login'], {

        queryParams: { returnUrl: '/checkout' }

      });

      return;

    }

    this.router.navigate(['/checkout']);

  }

}
