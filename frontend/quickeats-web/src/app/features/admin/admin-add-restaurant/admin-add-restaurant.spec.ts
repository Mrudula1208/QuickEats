import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { AdminAddRestaurant } from './admin-add-restaurant';
import { environment } from '../../../../environments/environment';

describe('AdminAddRestaurant', () => {
  let component: AdminAddRestaurant;
  let fixture: ComponentFixture<AdminAddRestaurant>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminAddRestaurant],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'admin/restaurants', component: AdminAddRestaurant }
        ]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminAddRestaurant);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    httpMock.verify();
  });

  it('should create and update imagePreview and isUploading signals reactively', async () => {
    expect(component).toBeTruthy();

    component.restaurant.name = 'Curry Bowl';
    component.restaurant.address = 'Indiranagar 100ft Rd';
    component.restaurant.phoneNumber = '9876543210';

    class MockFileReader {
      result: string | ArrayBuffer | null = 'data:image/png;base64,ADMINIMG';
      onload: (() => void) | null = null;
      readAsDataURL(): void {
        this.onload?.();
      }
    }
    vi.stubGlobal('FileReader', MockFileReader);

    const file = new File(['abc'], 'admin-rest.png', { type: 'image/png' });
    component.onFileSelected({ target: { files: [file] } } as unknown as Event);
    await fixture.whenStable();

    expect(component.imagePreview()).toBe('data:image/png;base64,ADMINIMG');
    expect(fixture.nativeElement.querySelector('img[alt="Preview"]')?.getAttribute('src')).toBe('data:image/png;base64,ADMINIMG');

    component.saveRestaurant();
    await fixture.whenStable();

    expect(component.isUploading()).toBe(true);
    const submitBtn = fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement;
    expect(submitBtn.textContent).toContain('Uploading...');

    const uploadReq = httpMock.expectOne(`${environment.apiUrl}/Image/upload/restaurants`);
    uploadReq.flush({ imageUrl: '/uploads/restaurants/admin-rest.png' });
    await fixture.whenStable();

    expect(component.isUploading()).toBe(false);

    const createReq = httpMock.expectOne(`${environment.apiUrl}/Restaurant`);
    expect(createReq.request.method).toBe('POST');
    expect(createReq.request.body.imageUrl).toBe('/uploads/restaurants/admin-rest.png');
    createReq.flush({ message: 'Created' });
  });
});
