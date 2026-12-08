import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { OwnerMenuItemFormComponent } from './owner-menu-item-form';
import { environment } from '../../../../environments/environment';

describe('OwnerMenuItemFormComponent', () => {
  let component: OwnerMenuItemFormComponent;
  let fixture: ComponentFixture<OwnerMenuItemFormComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [OwnerMenuItemFormComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'owner/menu/:id', component: OwnerMenuItemFormComponent }
        ]),
        provideToastr(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ restaurantId: '10', itemId: '5' })
            }
          }
        }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OwnerMenuItemFormComponent);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    httpMock.verify();
  });

  it('updates signals and UI for edit load, FileReader preview, upload state, and save', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Category`).flush([
      { id: 1, name: 'Starters' },
      { id: 2, name: 'Main Course' }
    ]);

    httpMock.expectOne(`${environment.apiUrl}/Menu/5`).flush({
      id: 5,
      restaurantId: 10,
      name: 'Butter Chicken',
      description: 'Rich gravy',
      price: 320,
      imageUrl: '',
      isAvailable: true,
      category: 'Main Course',
      isVeg: false,
      isBestseller: true,
      discountPercent: 10
    });

    await fixture.whenStable();

    expect(component.isEdit).toBe(true);
    expect(component.categories().length).toBe(2);
    expect(component.item().name).toBe('Butter Chicken');
    const nameInput = fixture.nativeElement.querySelector('input[name="name"]') as HTMLInputElement;
    expect(nameInput.value).toBe('Butter Chicken');

    class MockFileReader {
      result: string | ArrayBuffer | null = 'data:image/png;base64,MENU';
      onload: (() => void) | null = null;
      readAsDataURL(): void {
        this.onload?.();
      }
    }
    vi.stubGlobal('FileReader', MockFileReader);

    const file = new File(['abc'], 'dish.png', { type: 'image/png' });
    component.onFileSelected({ target: { files: [file] } } as unknown as Event);
    await fixture.whenStable();

    expect(component.imagePreview()).toBe('data:image/png;base64,MENU');
    expect(fixture.nativeElement.querySelector('img[alt="Preview"]')?.getAttribute('src')).toBe('data:image/png;base64,MENU');

    component.saveItem();
    await fixture.whenStable();

    expect(component.isUploading()).toBe(true);
    expect(fixture.nativeElement.textContent).toContain('Uploading...');

    const uploadReq = httpMock.expectOne(`${environment.apiUrl}/Image/upload/menu`);
    uploadReq.flush({ imageUrl: '/uploads/menu/dish.png' });
    await fixture.whenStable();

    expect(component.isUploading()).toBe(false);
    expect(component.isSaving()).toBe(true);

    const updateReq = httpMock.expectOne(`${environment.apiUrl}/Menu/5`);
    expect(updateReq.request.method).toBe('PUT');
    expect(updateReq.request.body.imageUrl).toBe('/uploads/menu/dish.png');
    updateReq.flush({ message: 'Updated' });
  });
});
