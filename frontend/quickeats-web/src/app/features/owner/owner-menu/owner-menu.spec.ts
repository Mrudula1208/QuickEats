import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { OwnerMenuComponent } from './owner-menu';
import { environment } from '../../../../environments/environment';

describe('OwnerMenuComponent', () => {
  let component: OwnerMenuComponent;
  let fixture: ComponentFixture<OwnerMenuComponent>;
  let httpMock: HttpTestingController;

  const mockItems = [
    {
      id: 1,
      restaurantId: 10,
      name: 'Paneer Tikka',
      description: 'Smoky',
      price: 200,
      imageUrl: '',
      isAvailable: true,
      category: 'Starters',
      isVeg: true,
      isBestseller: true,
      discountPercent: 10
    },
    {
      id: 2,
      restaurantId: 10,
      name: 'Butter Chicken',
      description: 'Rich',
      price: 350,
      imageUrl: '',
      isAvailable: false,
      category: 'Main Course',
      isVeg: false,
      isBestseller: false,
      discountPercent: 0
    }
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [OwnerMenuComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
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
    fixture = TestBed.createComponent(OwnerMenuComponent);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    httpMock.verify();
  });

  it('loads restaurant menu, filters by category/search, and toggles availability', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Menu/restaurant/10`).flush(mockItems);
    await fixture.whenStable();

    expect(component.isLoading()).toBe(false);
    expect(component.categories()).toEqual(['All', 'Starters', 'Main Course']);
    expect(component.getSalePrice(mockItems[0])).toBe(180);

    component.selectedCategory.set('Starters');
    expect(component.filteredItems().length).toBe(1);

    component.toggleAvailability(1);
    const toggleReq = httpMock.expectOne(`${environment.apiUrl}/Menu/1/toggle-availability`);
    expect(toggleReq.request.method).toBe('PATCH');
    toggleReq.flush({ message: 'Updated' });

    expect(component.menuItems().find(m => m.id === 1)?.isAvailable).toBe(false);
  });

  it('deletes menu item when confirmed and keeps state untouched on API failure', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Menu/restaurant/10`).flush(mockItems);
    await fixture.whenStable();

    vi.stubGlobal('confirm', () => true);

    // Failed delete keeps item
    component.deleteItem(2, 'Butter Chicken');
    const failDelReq = httpMock.expectOne(`${environment.apiUrl}/Menu/2`);
    expect(failDelReq.request.method).toBe('DELETE');
    failDelReq.flush({ message: 'Failed' }, { status: 500, statusText: 'Error' });
    expect(component.menuItems().length).toBe(2);

    // Successful delete removes item from signal
    component.deleteItem(2, 'Butter Chicken');
    httpMock.expectOne(`${environment.apiUrl}/Menu/2`).flush({ message: 'Deleted' });
    expect(component.menuItems().length).toBe(1);
    expect(component.menuItems()[0].id).toBe(1);
  });

  it('sets loadError when menu fetch fails and recovers on retry', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Menu/restaurant/10`).flush({ message: 'Error' }, { status: 500, statusText: 'Error' });
    await fixture.whenStable();

    expect(component.loadError()).toBe(true);
    expect(component.isLoading()).toBe(false);

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/Menu/restaurant/10`).flush([]);
    expect(component.loadError()).toBe(false);
  });
});
