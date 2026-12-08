import { Component, signal } from '@angular/core';
// Controls the Add / Edit Restaurant form.
// The same page is used for both:
//   /owner/restaurants/new            -> Add
//   /owner/restaurants/:id/edit       -> Edit

import { CommonModule } from '@angular/common';
// Required for Angular directives.

import { FormsModule } from '@angular/forms';
// Required for [(ngModel)].

import { ActivatedRoute, Router } from '@angular/router';
// ActivatedRoute reads the restaurant id from the URL.
// Router navigates back to the list.

import { OwnerNavComponent } from '../../../shared/owner-nav/owner-nav';
// Top navigation bar.

import { RestaurantService } from '../../../core/services/restaurant.service';
import { ImageService } from '../../../core/services/image.service';
import { Restaurant } from '../../../core/models/restaurant.model';
import { ToastrService } from 'ngx-toastr';
import { ImageUrlPipe } from '../../../shared/pipes/image-url.pipe';

@Component({
  selector: 'app-owner-restaurant-form',
  standalone: true,
  imports: [CommonModule, FormsModule, OwnerNavComponent, ImageUrlPipe],
  templateUrl: './owner-restaurant-form.html',
  styleUrl: './owner-restaurant-form.scss'
})
export class OwnerRestaurantFormComponent {

  // Edit mode when true, Add mode when false.
  isEdit = false;

  // Restaurant being added or edited.
  restaurant = signal<Restaurant>({
    id: 0,
    name: '',
    description: '',
    address: '',
    phoneNumber: '',
    imageUrl: '',
    isActive: true,
    openingTime: '09:00',
    closingTime: '22:00',
    isOpenNow: true,
    createdAt: '',
    deliveryCharge: 40,
    minimumOrder: 0
  });

  // File selected for upload.
  selectedFile: File | null = null;

  // Preview URL for selected image.
  imagePreview = signal('');

  // Is file currently uploading.
  isUploading = signal(false);

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private restaurantService: RestaurantService,
    private imageService: ImageService,
    private toastr: ToastrService
  ) {

    // Check the URL to decide Add or Edit.
    const id = this.route.snapshot.paramMap.get('id');

    if (id) {

      // Edit mode.
      this.isEdit = true;

      // Load the current restaurant data.
      this.restaurantService
        .getRestaurantById(Number(id))
        .subscribe({
          next: (data) => {
            this.restaurant.set(data);
          },
          error: () => this.toastr.error('Failed to load restaurant')
        });

    }

  }

  // When user selects a file.
  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.selectedFile = input.files[0];

      const reader = new FileReader();
      reader.onload = () => {
        this.imagePreview.set(reader.result as string);
      };
      reader.readAsDataURL(this.selectedFile);
    }
  }

  // Save the restaurant (Add or Edit).
  saveRestaurant(): void {

    // If a file is selected, upload it first.
    if (this.selectedFile) {
      this.isUploading.set(true);

      this.imageService.uploadImage(this.selectedFile, 'restaurants').subscribe({
        next: (response) => {
          this.restaurant.update(r => ({ ...r, imageUrl: response.imageUrl }));
          this.isUploading.set(false);
          this.submitRestaurant();
        },
        error: () => {
          this.isUploading.set(false);
          this.toastr.error('Failed to upload image');
        }
      });
    } else {
      this.submitRestaurant();
    }

  }

  private submitRestaurant(): void {
    const payload = this.restaurant();
    if (this.isEdit) {

      // Update existing restaurant.
      this.restaurantService
        .updateRestaurant(payload)
        .subscribe({
          next: () => {
            this.toastr.success('Restaurant updated');
            this.router.navigate(['/owner/restaurants']);
          },
          error: () => this.toastr.error('Failed to update restaurant')
        });

    }
    else {

      // Create a new restaurant.
      this.restaurantService
        .addRestaurant(payload)
        .subscribe({
          next: () => {
            this.toastr.success('Restaurant created');
            this.router.navigate(['/owner/restaurants']);
          },
          error: () => this.toastr.error('Failed to create restaurant')
        });

    }
  }

}
