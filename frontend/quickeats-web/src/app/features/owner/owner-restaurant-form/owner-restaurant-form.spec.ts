import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { OwnerRestaurantFormComponent } from './owner-restaurant-form';
import { environment } from '../../../../environments/environment';

describe('OwnerRestaurantFormComponent', () => {
  let component: OwnerRestaurantFormComponent;
  let fixture: ComponentFixture<OwnerRestaurantFormComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [OwnerRestaurantFormComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'owner/restaurants', component: OwnerRestaurantFormComponent }
        ]),
        provideToastr(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ id: '10' })
            }
          }
        }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OwnerRestaurantFormComponent);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    httpMock.verify();
  });

  it('loads restaurant signal state and updates FileReader preview and upload state reactively', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Restaurant/10`).flush({
      id: 10,
      name: 'Spice Villa',
      description: 'Authentic',
      address: 'Bandra West',
      phoneNumber: '9876543210',
      imageUrl: '',
      isActive: true,
      openingTime: '10:00',
      closingTime: '23:00',
      isOpenNow: true,
      createdAt: '',
      deliveryCharge: 30,
      minimumOrder: 120
    });

    await fixture.whenStable();

    expect(component.isEdit).toBe(true);
    expect(component.restaurant().name).toBe('Spice Villa');
    const nameInput = fixture.nativeElement.querySelector('input[name="name"]') as HTMLInputElement;
    expect(nameInput.value).toBe('Spice Villa');

    class MockFileReader {
      result: string | ArrayBuffer | null = 'data:image/png;base64,RESTAURANT';
      onload: (() => void) | null = null;
      readAsDataURL(): void {
        this.onload?.();
      }
    }
    vi.stubGlobal('FileReader', MockFileReader);

    const file = new File(['abc'], 'rest.png', { type: 'image/png' });
    component.onFileSelected({ target: { files: [file] } } as unknown as Event);
    await fixture.whenStable();

    expect(component.imagePreview()).toBe('data:image/png;base64,RESTAURANT');
    expect(fixture.nativeElement.querySelector('img[alt="New Preview"]')?.getAttribute('src')).toBe('data:image/png;base64,RESTAURANT');

    component.saveRestaurant();
    await fixture.whenStable();

    expect(component.isUploading()).toBe(true);
    expect(fixture.nativeElement.querySelector('.save-btn')?.textContent).toContain('Uploading...');

    const uploadReq = httpMock.expectOne(`${environment.apiUrl}/Image/upload/restaurants`);
    uploadReq.flush({ imageUrl: '/uploads/restaurants/rest.png' });
    await fixture.whenStable();

    expect(component.isUploading()).toBe(false);

    const updateReq = httpMock.expectOne(`${environment.apiUrl}/Restaurant/10`);
    expect(updateReq.request.method).toBe('PUT');
    expect(updateReq.request.body.imageUrl).toBe('/uploads/restaurants/rest.png');
    updateReq.flush({ message: 'Updated' });
  });
});
