// Import Component decorator.
import { Component, OnInit, signal } from '@angular/core';

// Import CommonModule.
import { CommonModule } from '@angular/common';

// Required for ngModel.
import { FormsModule } from '@angular/forms';

// Used for page navigation.
import { Router } from '@angular/router';

// Checkout data service.
import { CheckoutDataService } from '../../../core/services/checkout-data.service';

// Order service.
import { OrderService } from '../../../core/services/order.service';

// Payment service.
import { PaymentService } from '../../../core/services/payment.service';

// Cart service.
import { CartService } from '../../../core/services/cart.service';

// Toast notifications.
import { ToastrService } from 'ngx-toastr';
import { environment } from '../../../../environments/environment';

@Component({
  selector: 'app-payment',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule
  ],
  templateUrl: './payment.html',
  styleUrl: './payment.scss'
})

export class PaymentComponent implements OnInit {

  // Stores total amount to display on screen.
  amount = signal(0);

  // Stores selected payment method.
  paymentMethod = signal('Cash On Delivery');

  // Bill breakdown.
  foodTotal = 0;

  gstAmount = 0;

  deliveryFee = 0;

  platformFee = 0;

  couponDiscount = 0;

  // Prevents duplicate payment submissions.
  isProcessing = signal(false);

  // Preserves created order id across payment retries so another order is not created.
  createdOrderId = signal<number | null>(null);

  paymentFailed = signal(false);

  isLoadingOrder = signal(false);

  isRestoredFromServer = signal(false);

  isOnlinePaymentAvailable = !environment.production;

  constructor(

    // Reads data entered on Checkout page.
    private checkoutData: CheckoutDataService,

    // Saves completed orders.
    private orderService: OrderService,

    // Clears cart after successful payment.
    private cartService: CartService,

    // Saves payment information.
    private paymentService: PaymentService,

    // Used for page navigation.
    private router: Router,

    // Toast notifications.
    private toastr: ToastrService

  ) {

    // Read total amount from Checkout.
    this.amount.set(this.checkoutData.total);

    // Read bill breakdown.
    this.foodTotal = this.checkoutData.foodTotal;

    this.gstAmount = this.checkoutData.gstAmount;

    this.deliveryFee = this.checkoutData.deliveryFee;

    this.platformFee = this.checkoutData.platformFee;

    this.couponDiscount = this.checkoutData.couponDiscount;

    // Read payment method from checkout.
    const initialMethod = (!this.isOnlinePaymentAvailable && this.checkoutData.paymentMethod !== 'Cash On Delivery')
      ? 'Cash On Delivery'
      : this.checkoutData.paymentMethod;
    this.paymentMethod.set(initialMethod);

    const pendingOrderId = this.checkoutData.getPendingOrderId();
    this.createdOrderId.set(pendingOrderId);

    const hasCartItems = this.checkoutData.cartItems && this.checkoutData.cartItems.length > 0;
    if (!hasCartItems && pendingOrderId !== null) {
      this.isLoadingOrder.set(true);
    }

  }

  ngOnInit(): void {
    const hasCartItems = this.checkoutData.cartItems && this.checkoutData.cartItems.length > 0;
    if (hasCartItems) {
      return;
    }

    const savedOrderId = this.checkoutData.getPendingOrderId();
    if (!savedOrderId) {
      this.isLoadingOrder.set(false);
      this.router.navigate(['/cart']);
      return;
    }

    this.restorePendingOrderForRetry(savedOrderId);
  }

  private restorePendingOrderForRetry(orderId: number): void {
    this.isLoadingOrder.set(true);
    this.orderService.getOrderById(orderId).subscribe({
      next: (order) => {
        if (order.status === 'Cancelled') {
          this.clearPendingRetryState();
          this.isLoadingOrder.set(false);
          this.toastr.warning(`Order #${order.id} has been cancelled.`);
          this.router.navigate(['/orders']);
          return;
        }

        this.paymentService.getPaymentByOrderId(orderId).subscribe({
          next: (payment) => {
            if (payment.paymentStatus !== 'Failed') {
              this.clearPendingRetryState();
              this.isLoadingOrder.set(false);
              this.toastr.info(`Payment is already ${payment.paymentStatus.toLowerCase()} for Order #${order.id}.`);
              this.router.navigate(['/orders']);
              return;
            }

            this.applyRestoredOrder(order.id, order.totalAmount, order.paymentMethod);
          },
          error: (err) => {
            if (err?.status === 404) {
              this.applyRestoredOrder(order.id, order.totalAmount, order.paymentMethod);
              return;
            }

            this.clearPendingRetryState();
            this.isLoadingOrder.set(false);
            this.router.navigate(['/orders']);
          }
        });
      },
      error: () => {
        this.clearPendingRetryState();
        this.isLoadingOrder.set(false);
        this.router.navigate(['/cart']);
      }
    });
  }

  private applyRestoredOrder(orderId: number, totalAmount: number, paymentMethod: string): void {
    this.createdOrderId.set(orderId);
    this.checkoutData.setPendingOrderId(orderId);
    this.amount.set(totalAmount);
    this.paymentMethod.set((!this.isOnlinePaymentAvailable && paymentMethod !== 'Cash On Delivery')
      ? 'Cash On Delivery'
      : (paymentMethod || 'Cash On Delivery'));
    this.paymentFailed.set(true);
    this.isRestoredFromServer.set(true);
    this.isLoadingOrder.set(false);
  }

  private clearPendingRetryState(): void {
    this.createdOrderId.set(null);
    this.checkoutData.setPendingOrderId(null);
    this.paymentFailed.set(false);
    this.isRestoredFromServer.set(false);
  }

  // Runs when user clicks "Pay Now".
  payNow(): void {

    if (this.isProcessing() || this.isLoadingOrder()) return;

    if (!this.isOnlinePaymentAvailable && this.paymentMethod() !== 'Cash On Delivery') {
      this.paymentMethod.set('Cash On Delivery');
      this.toastr.warning('Online payments (UPI / Card) are unavailable in Production because no payment gateway is connected. Please use Cash on Delivery.');
      return;
    }

    const existingOrderId = this.createdOrderId();
    if (existingOrderId !== null) {
      this.isProcessing.set(true);
      this.placePayment(existingOrderId);
      return;
    }

    // Guard: redirect if no checkout data (direct URL access).
    if (!this.checkoutData.cartItems || this.checkoutData.cartItems.length === 0) {
      this.router.navigate(['/cart']);
      return;
    }

    this.isProcessing.set(true);
    this.paymentFailed.set(false);

    // Take the restaurant id from the first cart item.
    const restaurantId =
      this.checkoutData.cartItems[0].menu.restaurantId;

    // Build the order items the Backend expects.
    // Property names must match CreateOrderDto
    // and OrderItemDto in C#.
    const items =
      this.checkoutData.cartItems.map(item => ({
        MenuItemId: item.menu.id,
        Quantity: item.quantity
      }));

    // Create the Order on the Backend.
    // The Backend returns the new order id.
    this.orderService
      .createOrder({

        RestaurantId: restaurantId,

        DeliveryAddress: this.checkoutData.address,

        PhoneNumber: this.checkoutData.phone,

        PaymentMethod: this.paymentMethod(),

        Items: items,

        CouponCode: this.checkoutData.couponCode || null,

        TotalAmount: this.amount()

      })
      .subscribe({

        // Order created successfully.
        next: (orderId: number) => {
          this.createdOrderId.set(orderId);
          this.checkoutData.setPendingOrderId(orderId);

          // Create the Payment on the Backend.
          this.placePayment(orderId);

        },

        // Order creation failed.
        error: () => {
          this.isProcessing.set(false);
          this.toastr.error('Could not place your order. Please try again.');
        }

      });

  }

  // Create the Payment for the order.
  placePayment(orderId: number): void {

    const selectedMethod = this.paymentMethod();
    this.paymentService
      .addPayment(orderId, selectedMethod)
      .subscribe({

        // Payment saved.
        next: (response) => {

          // Reset checkout order state and empty cart.
          this.clearPendingRetryState();
          this.cartService.clearCart();

          if (response?.paymentStatus === 'Success') {
            this.toastr.success('Payment Successful');
          } else if (selectedMethod === 'Cash On Delivery') {
            this.toastr.success('Order placed with Cash on Delivery. Pay upon delivery.');
          } else {
            this.toastr.info('Order placed. Online payment is pending confirmation.');
          }

          // Navigate.
          this.router.navigate(['/orders']);

        },

        // Payment failed. Preserve createdOrderId unless order is invalid/cancelled/already paid.
        error: (err) => {
          this.isProcessing.set(false);
          const backendMsg = typeof err?.error?.message === 'string' ? err.error.message.toLowerCase() : '';
          if (
            err?.status === 403 ||
            err?.status === 404 ||
            backendMsg.includes('cancelled') ||
            backendMsg.includes('already exists')
          ) {
            this.clearPendingRetryState();
            this.toastr.warning(err?.error?.message || 'This order is no longer eligible for payment.');
            this.router.navigate(['/orders']);
            return;
          }

          this.checkoutData.setPendingOrderId(orderId);
          this.paymentFailed.set(true);
          this.toastr.error(`Payment failed for Order #${orderId}. Click Retry Payment to try again.`);
        }

      });

  }

}
