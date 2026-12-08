import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { OwnerNavComponent } from '../../../shared/owner-nav/owner-nav';
import { MenuService } from '../../../core/services/menu.service';
import { CategoryService } from '../../../core/services/category.service';
import { ImageService } from '../../../core/services/image.service';
import { MenuItem } from '../../../core/models/menu.model';
import { Category } from '../../../core/models/category.model';
import { ToastrService } from 'ngx-toastr';
import { ImageUrlPipe } from '../../../shared/pipes/image-url.pipe';

@Component({
  selector: 'app-owner-menu-item-form',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink, OwnerNavComponent, ImageUrlPipe],
  templateUrl: './owner-menu-item-form.html',
  styleUrl: './owner-menu-item-form.scss'
})
export class OwnerMenuItemFormComponent {

  isEdit = false;
  restaurantId = 0;
  isSaving = signal(false);

  item = signal<MenuItem>({
    id: 0, restaurantId: 0, name: '', description: '', price: 0,
    imageUrl: '', isAvailable: true, category: 'Main Course',
    isVeg: true, isBestseller: false, discountPercent: 0
  });

  selectedFile: File | null = null;
  imagePreview = signal('');
  isUploading = signal(false);
  categories = signal<Category[]>([]);

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private menuService: MenuService,
    private categoryService: CategoryService,
    private imageService: ImageService,
    private toastr: ToastrService
  ) {
    this.restaurantId = Number(this.route.snapshot.paramMap.get('restaurantId'));
    this.categoryService.getCategories().subscribe({
      next: (data) => this.categories.set(data),
      error: () => {}
    });

    const itemId = this.route.snapshot.paramMap.get('itemId');
    if (itemId) {
      this.isEdit = true;
      this.menuService.getMenuById(Number(itemId)).subscribe({
        next: (data) => this.item.set(data),
        error: () => this.toastr.error('Failed to load menu item')
      });
    }
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (input.files && input.files.length > 0) {
      this.selectedFile = input.files[0];
      const reader = new FileReader();
      reader.onload = () => this.imagePreview.set(reader.result as string);
      reader.readAsDataURL(this.selectedFile);
    }
  }

  saveItem(): void {
    if (this.selectedFile) {
      this.isUploading.set(true);
      this.imageService.uploadImage(this.selectedFile, 'menu').subscribe({
        next: (response) => {
          this.item.update(current => ({ ...current, imageUrl: response.imageUrl }));
          this.isUploading.set(false);
          this.submitItem();
        },
        error: () => {
          this.isUploading.set(false);
          this.toastr.error('Failed to upload image');
        }
      });
    } else {
      this.submitItem();
    }
  }

  private submitItem(): void {
    this.isSaving.set(true);
    const currentItem = this.item();
    if (this.isEdit) {
      const dto = {
        name: currentItem.name, description: currentItem.description,
        price: currentItem.price, imageUrl: currentItem.imageUrl,
        isAvailable: currentItem.isAvailable, category: currentItem.category,
        isVeg: currentItem.isVeg, isBestseller: currentItem.isBestseller,
        discountPercent: currentItem.discountPercent
      };
      this.menuService.updateMenuData(currentItem.id, dto).subscribe({
        next: () => {
          this.toastr.success('Menu item updated');
          this.router.navigate(['/owner/menu', this.restaurantId]);
        },
        error: () => { this.isSaving.set(false); this.toastr.error('Failed to update item'); }
      });
    } else {
      const createPayload: MenuItem = { ...currentItem, restaurantId: this.restaurantId };
      this.menuService.addMenu(createPayload).subscribe({
        next: () => {
          this.toastr.success('Menu item created');
          this.router.navigate(['/owner/menu', this.restaurantId]);
        },
        error: () => { this.isSaving.set(false); this.toastr.error('Failed to create item'); }
      });
    }
  }
}
