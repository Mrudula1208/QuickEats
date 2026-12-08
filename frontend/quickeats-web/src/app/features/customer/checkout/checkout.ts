import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { CheckoutService } from '../../../core/services/checkout.service';
import { CheckoutDataService } from '../../../core/services/checkout-data.service';
import { CartService } from '../../../core/services/cart.service';
import { RestaurantService } from '../../../core/services/restaurant.service';
import { SavedAddressService } from '../../../core/services/saved-address.service';
import { CheckoutModel } from '../../../core/models/checkout.model';
import { CartItem } from '../../../core/models/cart-item.model';
import { SavedAddressModel } from '../../../core/models/saved-address.model';
import { environment } from '../../../../environments/environment';
import { ToastrService } from 'ngx-toastr';

@Component({
  selector: 'app-checkout',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './checkout.html',
  styleUrl: './checkout.scss'
})
export class CheckoutComponent {

  customerCartItems = signal<CartItem[]>([]);
  savedAddresses = signal<SavedAddressModel[]>([]);
  submitted = false;
  errors: { [key: string]: string } = {};
  selectedAddressId: number | null = null;
  showAddAddress = false;
  isPlacing = false;
  isLoadingSettings = signal(false);
  isOnlinePaymentAvailable = !environment.production;

  newAddress: SavedAddressModel = {
    addressId: 0,
    customerName: '',
    phoneNumber: '',
    houseNumber: '',
    area: '',
    landmark: '',
    city: '',
    state: '',
    pincode: '',
    addressType: 'Home',
    isDefault: false
  };

  customerCheckout: CheckoutModel = {
    deliveryAddress: '',
    landmark: '',
    phoneNumber: '',
    deliveryInstruction: '',
    paymentMethod: 'Cash On Delivery',
    couponCode: '',
    subTotal: 0,
    gstAmount: 0,
    deliveryCharge: 0,
    platformFee: 10,
    discountAmount: 0,
    grandTotal: 0,
    rewardPoints: 0
  };

  constructor(
    public cartService: CartService,
    private restaurantService: RestaurantService,
    private checkoutService: CheckoutService,
    private checkoutData: CheckoutDataService,
    private savedAddressService: SavedAddressService,
    private router: Router,
    private toastr: ToastrService
  ) {
    this.customerCartItems = this.cartService.cartItems;
    this.loadRestaurantSettings();
    this.loadAddresses();
    this.calculateBill();
  }

  loadRestaurantSettings(): void {
    const firstItem = this.customerCartItems()[0];
    if (!firstItem) {
      this.isLoadingSettings.set(false);
      return;
    }

    this.isLoadingSettings.set(true);
    this.restaurantService
      .getRestaurantById(firstItem.menu.restaurantId)
      .subscribe({
        next: (data) => {
          this.cartService.setDeliverySettings(data.deliveryCharge, 500, data.minimumOrder);
          if (this.cartService.revalidateAppliedCoupon()) {
            this.toastr.info('Applied coupon was removed because your cart no longer qualifies.');
          }
          this.calculateBill();
          this.isLoadingSettings.set(false);
        },
        error: () => {
          this.isLoadingSettings.set(false);
          this.toastr.warning('Could not refresh restaurant delivery settings.');
        }
      });
  }

  loadAddresses(): void {
    this.savedAddressService.getAddresses().subscribe({
      next: (data) => {
        this.savedAddresses.set(data);
        const defaultAddr = data.find(a => a.isDefault);
        if (defaultAddr) {
          this.selectAddress(defaultAddr);
        }
      },
      error: () => {}
    });
  }

  selectAddress(addr: SavedAddressModel): void {
    this.selectedAddressId = addr.addressId;
    this.customerCheckout.deliveryAddress = `${addr.houseNumber}, ${addr.area}, ${addr.city}, ${addr.state} - ${addr.pincode}`;
    this.customerCheckout.landmark = addr.landmark;
    this.customerCheckout.phoneNumber = addr.phoneNumber;
    this.errors = {};
  }

  toggleAddAddress(): void {
    this.showAddAddress = !this.showAddAddress;
  }

  saveNewAddress(): void {
    const customerName = this.newAddress.customerName?.trim() || '';
    const phoneNumber = this.newAddress.phoneNumber?.trim() || '';
    const houseNumber = this.newAddress.houseNumber?.trim() || '';
    const area = this.newAddress.area?.trim() || '';
    const city = this.newAddress.city?.trim() || '';
    const state = this.newAddress.state?.trim() || '';
    const pincode = this.newAddress.pincode?.trim() || '';

    if (
      customerName.length < 2 ||
      !houseNumber ||
      area.length < 2 ||
      city.length < 2 ||
      state.length < 2 ||
      !pincode
    ) {
      this.toastr.warning('Please fill in all required address fields');
      return;
    }
    if (!/^\d{10,15}$/.test(phoneNumber)) {
      this.toastr.warning('Please enter a valid 10 to 15 digit phone number');
      return;
    }
    if (!/^\d{6}$/.test(pincode)) {
      this.toastr.warning('Please enter a valid 6-digit pincode');
      return;
    }

    const sanitizedAddress: SavedAddressModel = {
      ...this.newAddress,
      customerName,
      phoneNumber,
      houseNumber,
      area,
      city,
      state,
      pincode,
      landmark: this.newAddress.landmark?.trim() || ''
    };
    const createdCopy: SavedAddressModel = { ...sanitizedAddress };
    this.savedAddressService.addAddress(sanitizedAddress).subscribe({
      next: () => {
        this.showAddAddress = false;
        this.newAddress = {
          addressId: 0, customerName: '', phoneNumber: '', houseNumber: '',
          area: '', landmark: '', city: '', state: '', pincode: '',
          addressType: 'Home', isDefault: false
        };
        this.toastr.success('Address saved successfully');
        this.savedAddressService.getAddresses().subscribe({
          next: (data) => {
            this.savedAddresses.set(data);
            const matched = data.find(
              a => a.houseNumber === createdCopy.houseNumber
                && a.area === createdCopy.area
                && a.phoneNumber === createdCopy.phoneNumber
            ) ?? data[data.length - 1];
            if (matched) {
              this.selectAddress(matched);
            }
          },
          error: () => {
            this.savedAddresses.set([...this.savedAddresses(), createdCopy]);
            this.selectAddress(createdCopy);
          }
        });
      },
      error: () => { this.toastr.error('Failed to save address'); }
    });
  }

  selectPayment(method: string): void {
    if (!this.isOnlinePaymentAvailable && method !== 'Cash On Delivery') {
      this.customerCheckout.paymentMethod = 'Cash On Delivery';
      this.toastr.info('Online payments (UPI / Card) are currently unavailable in Production because no payment gateway is configured. Please use Cash on Delivery.');
      return;
    }

    this.customerCheckout.paymentMethod = method;
  }

  validateForm(): boolean {
    this.errors = {};

    if (this.cartService.isBelowMinimumOrder()) {
      this.errors['minimumOrder'] = `Minimum order is ₹${this.cartService.minimumOrder()}.`;
    }

    if (!this.customerCheckout.deliveryAddress.trim()) {
      this.errors['deliveryAddress'] = 'Delivery address is required.';
    } else if (this.customerCheckout.deliveryAddress.trim().length < 5) {
      this.errors['deliveryAddress'] = 'Delivery address must be at least 5 characters.';
    } else if (this.customerCheckout.deliveryAddress.trim().length > 500) {
      this.errors['deliveryAddress'] = 'Delivery address cannot exceed 500 characters.';
    }

    if (!this.customerCheckout.phoneNumber.trim()) {
      this.errors['phoneNumber'] = 'Phone number is required.';
    } else if (!/^\d{10,15}$/.test(this.customerCheckout.phoneNumber.trim())) {
      this.errors['phoneNumber'] = 'Please enter a valid 10 to 15 digit phone number.';
    }

    return Object.keys(this.errors).length === 0;
  }

  calculateBill(): void {
    this.cartService.revalidateAppliedCoupon();
    this.customerCheckout.subTotal = this.cartService.getFoodTotal();
    this.customerCheckout.gstAmount = this.cartService.getGstAmount();
    this.customerCheckout.platformFee = this.cartService.getPlatformFee();
    this.customerCheckout.deliveryCharge = this.cartService.getDeliveryFee();
    this.customerCheckout.discountAmount = this.cartService.getCouponDiscount();
    this.customerCheckout.couponCode = this.cartService.getCouponCode();
    this.customerCheckout.rewardPoints = Math.floor(this.customerCheckout.subTotal / 100);
    this.customerCheckout.grandTotal = Math.max(
      0,
      this.customerCheckout.subTotal +
        this.customerCheckout.gstAmount +
        this.customerCheckout.deliveryCharge +
        this.customerCheckout.platformFee -
        this.customerCheckout.discountAmount
    );
  }

  placeOrder(): void {
    if (this.isLoadingSettings()) {
      this.toastr.info('Loading restaurant delivery settings. Please wait a moment.');
      return;
    }

    this.calculateBill();
    this.submitted = true;
    this.isPlacing = true;

    if (!this.validateForm()) {
      this.isPlacing = false;
      return;
    }

    this.checkoutService.saveCheckoutDetails(this.customerCheckout);

    this.checkoutData.setPendingOrderId(null);
    this.checkoutData.address =
      this.customerCheckout.deliveryAddress +
      (this.customerCheckout.landmark ? ', ' + this.customerCheckout.landmark : '');

    this.checkoutData.phone = this.customerCheckout.phoneNumber;
    this.checkoutData.cartItems = this.cartService.cartItems();
    this.checkoutData.total = this.customerCheckout.grandTotal;
    this.checkoutData.foodTotal = this.customerCheckout.subTotal;
    this.checkoutData.gstAmount = this.customerCheckout.gstAmount;
    this.checkoutData.deliveryFee = this.customerCheckout.deliveryCharge;
    this.checkoutData.platformFee = this.customerCheckout.platformFee;
    this.checkoutData.couponDiscount = this.customerCheckout.discountAmount;
    this.checkoutData.couponCode = this.customerCheckout.couponCode;
    this.checkoutData.paymentMethod = this.customerCheckout.paymentMethod;

    this.router.navigate(['/payment']);
  }
}
