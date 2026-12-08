import { Component, signal, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ProfileService } from '../../../core/services/profile.service';
import { ProfileModel } from '../../../core/models/profile.model';
import { SavedAddressService } from '../../../core/services/saved-address.service';
import { SavedAddressModel } from '../../../core/models/saved-address.model';
import { ImageService } from '../../../core/services/image.service';
import { AuthService } from '../../../core/services/auth.service';
import { UserService } from '../../../core/services/user.service';
import { OrderService } from '../../../core/services/order.service';
import { OrderModel } from '../../../core/models/order.model';
import { FavoriteService } from '../../../core/services/favorite.service';
import { FavoriteModel } from '../../../core/models/favorite.model';
import { ToastrService } from 'ngx-toastr';
import { ImageUrlPipe } from '../../../shared/pipes/image-url.pipe';

@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, ImageUrlPipe],
  templateUrl: './profile.html',
  styleUrl: './profile.scss',
})
export class ProfileComponent implements OnInit {
  profile: ProfileModel;
  isEditing = signal(false);
  selectedFile: File | null = null;
  imagePreview = '';
  isUploading = signal(false);
  isSaving = signal(false);
  isLoadingProfile = signal(true);

  addresses = signal<SavedAddressModel[]>([]);
  isLoadingAddresses = signal(true);
  showAddressForm = signal(false);
  isSavingAddress = signal(false);
  editingAddressId = signal<number | null>(null);

  recentOrders = signal<OrderModel[]>([]);
  isLoadingOrders = signal(true);

  favorites = signal<FavoriteModel[]>([]);
  isLoadingFavorites = signal(true);

  readonly isPasswordChangeSupported = false;

  userName = '';
  userRole = '';
  userImage = '';
  userEmail = '';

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
    isDefault: false,
  };

  private editBackup: ProfileModel | null = null;

  constructor(
    private profileService: ProfileService,
    private addressService: SavedAddressService,
    private imageService: ImageService,
    private authService: AuthService,
    private userService: UserService,
    private orderService: OrderService,
    private favoriteService: FavoriteService,
    private router: Router,
    private toastr: ToastrService,
  ) {
    this.profile = this.profileService.getProfile();
    this.userName = localStorage.getItem('name') || this.profile.fullName;
    this.userRole = localStorage.getItem('role') || 'Customer';
    this.userImage = localStorage.getItem('profileImageUrl') || this.profile.profileImage;
    this.userEmail = localStorage.getItem('email') || this.profile.email;
  }

  ngOnInit(): void {
    this.loadProfile();
    this.loadAddresses();
    this.loadRecentOrders();
    this.loadFavorites();
  }

  loadProfile(): void {
    this.isLoadingProfile.set(true);
    this.profile = this.profileService.getProfile();
    this.userService.getCurrentUser().subscribe({
      next: (user) => {
        this.profile = {
          ...this.profile,
          fullName: user.name || '',
          email: user.email || '',
          phoneNumber: user.phoneNumber || '',
          profileImage: user.profileImageUrl || '',
        };
        this.profileService.updateProfile(this.profile);
        this.userName = this.profile.fullName;
        this.userEmail = this.profile.email;
        this.userImage = this.profile.profileImage;
        if (user.name) localStorage.setItem('name', user.name);
        if (user.email) localStorage.setItem('email', user.email);
        if (user.profileImageUrl) localStorage.setItem('profileImageUrl', user.profileImageUrl);
        this.isLoadingProfile.set(false);
      },
      error: () => {
        this.userName = localStorage.getItem('name') || this.profile.fullName;
        this.userEmail = localStorage.getItem('email') || this.profile.email;
        this.userImage = localStorage.getItem('profileImageUrl') || this.profile.profileImage;
        this.isLoadingProfile.set(false);
        this.toastr.error('Failed to load profile from server');
      },
    });
  }

  loadAddresses(): void {
    this.isLoadingAddresses.set(true);
    this.addressService.getAddresses().subscribe({
      next: (data) => {
        this.addresses.set(data);
        this.isLoadingAddresses.set(false);
      },
      error: () => {
        this.isLoadingAddresses.set(false);
      },
    });
  }

  loadRecentOrders(): void {
    this.isLoadingOrders.set(true);
    const userId = localStorage.getItem('userId');
    if (!userId) {
      this.isLoadingOrders.set(false);
      return;
    }
    this.orderService.getUserOrders(Number(userId)).subscribe({
      next: (orders) => {
        const sorted = orders.sort(
          (a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime(),
        );
        this.recentOrders.set(sorted.slice(0, 5));
        this.isLoadingOrders.set(false);
      },
      error: () => {
        this.isLoadingOrders.set(false);
      },
    });
  }

  loadFavorites(): void {
    this.isLoadingFavorites.set(true);
    this.favoriteService.getFavorites().subscribe({
      next: (favs) => {
        this.favorites.set(favs.slice(0, 6));
        this.isLoadingFavorites.set(false);
      },
      error: () => {
        this.isLoadingFavorites.set(false);
      },
    });
  }

  toggleEdit(): void {
    if (this.isEditing()) {
      if (this.editBackup) {
        this.profile = { ...this.editBackup };
        this.editBackup = null;
      }
      this.selectedFile = null;
      this.imagePreview = '';
      this.isEditing.set(false);
    } else {
      this.editBackup = { ...this.profile };
      this.isEditing.set(true);
    }
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      const file = input.files[0];
      if (file.size > 5 * 1024 * 1024) {
        this.toastr.error('Image must be under 5MB');
        return;
      }
      if (!['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
        this.toastr.error('Only JPG, PNG, WebP images are allowed');
        return;
      }
      this.selectedFile = file;
      const reader = new FileReader();
      reader.onload = () => {
        this.imagePreview = reader.result as string;
      };
      reader.readAsDataURL(this.selectedFile);
    }
  }

  saveProfile(): void {
    const trimmedName = this.profile.fullName?.trim() || '';
    const trimmedPhone = this.profile.phoneNumber?.trim() || '';

    if (trimmedName.length < 2) {
      this.toastr.error('Full name must be at least 2 characters');
      return;
    }
    if (!/^\d{10,15}$/.test(trimmedPhone)) {
      this.toastr.error('Please enter a valid 10 to 15 digit phone number');
      return;
    }

    this.isSaving.set(true);

    if (this.selectedFile) {
      this.isUploading.set(true);
      this.imageService.uploadImage(this.selectedFile, 'profile').subscribe({
        next: (response) => {
          this.userService.updateProfileImage(response.imageUrl).subscribe({
            next: () => {
              this.profile.profileImage = response.imageUrl;
              localStorage.setItem('profileImageUrl', response.imageUrl);
              this.userImage = response.imageUrl;
              this.isUploading.set(false);
              this.persistProfile(trimmedName, trimmedPhone);
            },
            error: (err) => {
              this.isUploading.set(false);
              this.isSaving.set(false);
              this.toastr.error(err.error?.message || 'Failed to save profile image');
            },
          });
        },
        error: (err) => {
          this.isUploading.set(false);
          this.isSaving.set(false);
          this.toastr.error(err.error?.message || 'Failed to upload image');
        },
      });
    } else {
      this.persistProfile(trimmedName, trimmedPhone);
    }
  }

  private persistProfile(trimmedName: string, trimmedPhone: string): void {
    this.userService.updateProfile({ name: trimmedName, phoneNumber: trimmedPhone }).subscribe({
      next: () => {
        this.profile.fullName = trimmedName;
        this.profile.phoneNumber = trimmedPhone;
        this.profileService.updateProfile(this.profile);
        localStorage.setItem('name', trimmedName);
        this.userName = trimmedName;
        this.userEmail = this.profile.email;
        this.isEditing.set(false);
        this.isSaving.set(false);
        this.selectedFile = null;
        this.imagePreview = '';
        this.editBackup = null;
        this.toastr.success('Profile updated successfully');
      },
      error: (err) => {
        this.isSaving.set(false);
        this.toastr.error(err.error?.message || 'Failed to update profile');
      },
    });
  }

  openAddressForm(): void {
    this.editingAddressId.set(null);
    this.newAddress = {
      addressId: 0,
      customerName: this.profile.fullName,
      phoneNumber: this.profile.phoneNumber,
      houseNumber: '',
      area: '',
      landmark: '',
      city: this.profile.city,
      state: this.profile.state,
      pincode: '',
      addressType: 'Home',
      isDefault: this.addresses().length === 0,
    };
    this.showAddressForm.set(true);
  }

  editAddress(addr: SavedAddressModel): void {
    this.editingAddressId.set(addr.addressId);
    this.newAddress = { ...addr };
    this.showAddressForm.set(true);
  }

  cancelAddressForm(): void {
    this.showAddressForm.set(false);
    this.editingAddressId.set(null);
  }

  saveAddress(): void {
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
      this.toastr.error('Please fill in all required address fields');
      return;
    }
    if (!/^\d{10,15}$/.test(phoneNumber)) {
      this.toastr.error('Please enter a valid 10 to 15 digit contact phone number');
      return;
    }
    if (!/^\d{6}$/.test(pincode)) {
      this.toastr.error('Please enter a valid 6-digit pincode');
      return;
    }

    const payload: SavedAddressModel = {
      ...this.newAddress,
      customerName,
      phoneNumber,
      houseNumber,
      area,
      city,
      state,
      pincode,
      landmark: this.newAddress.landmark?.trim() || '',
    };

    const editingId = this.editingAddressId();
    this.isSavingAddress.set(true);

    const request$ = editingId
      ? this.addressService.updateAddress(editingId, { ...payload, addressId: editingId })
      : this.addressService.addAddress(payload);

    request$.subscribe({
      next: () => {
        this.toastr.success(editingId ? 'Address updated successfully' : 'Address saved successfully');
        this.showAddressForm.set(false);
        this.editingAddressId.set(null);
        this.isSavingAddress.set(false);
        this.loadAddresses();
      },
      error: (err) => {
        this.isSavingAddress.set(false);
        this.toastr.error(err.error?.message || 'Failed to save address');
      },
    });
  }

  deleteAddress(addressId: number): void {
    this.addressService.deleteAddress(addressId).subscribe({
      next: () => {
        this.toastr.success('Address deleted');
        this.loadAddresses();
      },
      error: () => {
        this.toastr.error('Failed to delete address');
      },
    });
  }

  setDefault(addressId: number): void {
    this.addressService.setDefaultAddress(addressId).subscribe({
      next: () => {
        this.toastr.success('Default address updated');
        this.loadAddresses();
      },
      error: () => {
        this.toastr.error('Failed to update default address');
      },
    });
  }

  getAddressIcon(type: string): string {
    switch (type?.toLowerCase()) {
      case 'home':
        return 'home';
      case 'office':
        return 'work';
      default:
        return 'location_on';
    }
  }

  getOrderStatusClass(status: string): string {
    switch (status?.toLowerCase()) {
      case 'delivered':
        return 'status-delivered';
      case 'cancelled':
        return 'status-cancelled';
      case 'pending':
        return 'status-pending';
      case 'confirmed':
        return 'status-confirmed';
      case 'preparing':
        return 'status-preparing';
      case 'out for delivery':
        return 'status-out';
      default:
        return 'status-default';
    }
  }

  logout(): void {
    this.authService.logout();
    this.toastr.success('You have been logged out');
    this.router.navigate(['/']);
  }
}
