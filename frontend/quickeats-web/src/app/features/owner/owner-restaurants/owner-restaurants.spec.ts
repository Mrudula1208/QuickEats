import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { OwnerRestaurantsComponent } from './owner-restaurants';
import { environment } from '../../../../environments/environment';

describe('OwnerRestaurantsComponent', () => {
  let component: OwnerRestaurantsComponent;
  let fixture: ComponentFixture<OwnerRestaurantsComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [OwnerRestaurantsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OwnerRestaurantsComponent);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('loads owner restaurants and updates status via PATCH toggle-status', async () => {
    const req = httpMock.expectOne(`${environment.apiUrl}/Restaurant/mine`);
    expect(req.request.method).toBe('GET');
    req.flush([
      {
        id: 10,
        name: 'Spice Villa',
        description: 'Authentic',
        address: 'MG Road',
        phoneNumber: '9876543210',
        imageUrl: '',
        isActive: true,
        openingTime: '09:00',
        closingTime: '22:00',
        isOpenNow: true,
        createdAt: '',
        deliveryCharge: 40,
        minimumOrder: 0
      }
    ]);

    await fixture.whenStable();
    expect(component.isLoading()).toBe(false);
    expect(component.restaurant?.name).toBe('Spice Villa');

    component.toggleStatus(10);
    const toggleReq = httpMock.expectOne(`${environment.apiUrl}/Restaurant/10/toggle-status`);
    expect(toggleReq.request.method).toBe('PATCH');
    toggleReq.flush({ message: 'Toggled' });

    httpMock.expectOne(`${environment.apiUrl}/Restaurant/mine`).flush([
      { id: 10, name: 'Spice Villa', isActive: false }
    ]);
    await fixture.whenStable();
    expect(component.restaurant?.isActive).toBe(false);
  });

  it('handles load failure and ownership/update errors gracefully', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Restaurant/mine`).flush(
      { message: 'Server error' },
      { status: 500, statusText: 'Server Error' }
    );
    await fixture.whenStable();
    expect(component.isLoading()).toBe(false);
    expect(component.loadError()).toBe('Could not load your restaurant. Please try again.');

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/Restaurant/mine`).flush([{ id: 10, name: 'Spice Villa' }]);

    component.toggleStatus(10);
    httpMock.expectOne(`${environment.apiUrl}/Restaurant/10/toggle-status`).flush(
      { message: 'Forbidden' },
      { status: 403, statusText: 'Forbidden' }
    );
    httpMock.expectNone(`${environment.apiUrl}/Restaurant/mine`);
  });
});
