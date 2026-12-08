import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { AdminEditMenu } from './admin-edit-menu';
import { environment } from '../../../../environments/environment';
import { resolveImageUrl } from '../../../core/utils/image-url.util';

describe('AdminEditMenu', () => {
  let component: AdminEditMenu;
  let fixture: ComponentFixture<AdminEditMenu>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminEditMenu],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ id: '12' })
            }
          }
        }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminEditMenu);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should create and resolve existing uploaded image preview while preserving raw menu.imageUrl', () => {
    httpMock.expectOne(`${environment.apiUrl}/Menu/12`).flush({
      id: 12,
      restaurantId: 3,
      name: 'Margherita',
      description: 'Classic',
      price: 250,
      imageUrl: '/uploads/menu/pizza.jpg',
      isAvailable: true,
      category: 'Pizza',
      isVeg: true,
      isBestseller: false,
      discountPercent: 0
    });
    httpMock.expectOne(`${environment.apiUrl}/Restaurant`).flush([]);
    httpMock.expectOne(`${environment.apiUrl}/Category`).flush([]);

    expect(component).toBeTruthy();
    expect(component.menu.imageUrl).toBe('/uploads/menu/pizza.jpg');
    expect(component.imagePreview()).toBe(resolveImageUrl('/uploads/menu/pizza.jpg'));
  });
});

