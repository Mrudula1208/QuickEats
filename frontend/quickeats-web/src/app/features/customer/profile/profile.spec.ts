import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { ProfileComponent } from './profile';
import { environment } from '../../../../environments/environment';

describe('ProfileComponent', () => {
  let component: ProfileComponent;
  let fixture: ComponentFixture<ProfileComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [ProfileComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ProfileComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne(`${environment.apiUrl}/User/me`).flush({
      id: 42,
      name: 'Riya',
      email: 'riya@test.com',
      phoneNumber: '9876543210',
      role: 'Customer',
      profileImageUrl: ''
    });
    httpMock.expectOne(`${environment.apiUrl}/SavedAddress`).flush([]);
    httpMock.expectOne(`${environment.apiUrl}/Favorite`).flush([]);
    await fixture.whenStable();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    httpMock.verify();
    localStorage.clear();
  });

  it('loads user profile and explains password change unavailability cleanly', () => {
    expect(component).toBeTruthy();
    expect(component.isPasswordChangeSupported).toBe(false);
    expect(component.userName).toBe('Riya');

    const html = fixture.nativeElement as HTMLElement;
    expect(html.querySelector('input[type="password"]')).toBeNull();
    expect(html.textContent).toContain('Self-service password updates are not available right now');
    expect(html.textContent).not.toContain('support@quickeats.com');
  });

  it('uploads selected profile image and saves updated profile fields', async () => {
    class MockFileReader {
      result: string | ArrayBuffer | null = 'data:image/png;base64,AVATAR';
      onload: (() => void) | null = null;
      readAsDataURL(): void {
        this.onload?.();
      }
    }
    vi.stubGlobal('FileReader', MockFileReader);

    const file = new File(['abc'], 'avatar.png', { type: 'image/png' });
    component.onFileSelected({ target: { files: [file] } } as unknown as Event);
    expect(component.imagePreview).toBe('data:image/png;base64,AVATAR');

    component.profile.fullName = '  Riya Sharma  ';
    component.profile.phoneNumber = '9820112233';
    component.saveProfile();

    const uploadReq = httpMock.expectOne(`${environment.apiUrl}/Image/upload/profile`);
    expect(uploadReq.request.method).toBe('POST');
    uploadReq.flush({ imageUrl: '/uploads/profile/avatar.png' });

    const imgReq = httpMock.expectOne(`${environment.apiUrl}/User/profile-image`);
    expect(imgReq.request.method).toBe('PUT');
    expect(imgReq.request.body).toEqual({ profileImageUrl: '/uploads/profile/avatar.png' });
    imgReq.flush({ message: 'Image updated' });

    const profileReq = httpMock.expectOne(`${environment.apiUrl}/User/profile`);
    expect(profileReq.request.method).toBe('PUT');
    expect(profileReq.request.body).toEqual({ name: 'Riya Sharma', phoneNumber: '9820112233' });
    profileReq.flush({ message: 'Updated' });

    await fixture.whenStable();
    expect(component.userName).toBe('Riya Sharma');
    expect(component.userImage).toBe('/uploads/profile/avatar.png');
    expect(localStorage.getItem('name')).toBe('Riya Sharma');
    expect(component.isSaving()).toBe(false);
  });

  it('creates, sets default, and deletes saved addresses with reloads', async () => {
    component.openAddressForm();
    component.newAddress = {
      addressId: 0,
      customerName: 'Riya Sharma',
      phoneNumber: '9820112233',
      houseNumber: '10B',
      area: 'Bandra West',
      landmark: '',
      city: 'Mumbai',
      state: 'Maharashtra',
      pincode: '400050',
      addressType: 'Home',
      isDefault: true
    };
    component.saveAddress();

    const addReq = httpMock.expectOne(`${environment.apiUrl}/SavedAddress`);
    expect(addReq.request.method).toBe('POST');
    addReq.flush('Created');

    httpMock.expectOne(`${environment.apiUrl}/SavedAddress`).flush([
      { ...component.newAddress, addressId: 9 }
    ]);
    await fixture.whenStable();
    expect(component.addresses().length).toBe(1);
    expect(component.showAddressForm()).toBe(false);

    component.setDefault(9);
    const defaultReq = httpMock.expectOne(`${environment.apiUrl}/SavedAddress/default/9`);
    expect(defaultReq.request.method).toBe('PUT');
    defaultReq.flush('Updated');
    httpMock.expectOne(`${environment.apiUrl}/SavedAddress`).flush([]);

    component.deleteAddress(9);
    const delReq = httpMock.expectOne(`${environment.apiUrl}/SavedAddress/9`);
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush('Deleted');
    httpMock.expectOne(`${environment.apiUrl}/SavedAddress`).flush([]);
  });
});
