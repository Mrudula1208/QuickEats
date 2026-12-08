import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { OwnerDashboardComponent } from './owner-dashboard';
import { environment } from '../../../../environments/environment';

describe('OwnerDashboardComponent', () => {
  let component: OwnerDashboardComponent;
  let fixture: ComponentFixture<OwnerDashboardComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [OwnerDashboardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(OwnerDashboardComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('excludes cancelled orders from popular items and collected revenue', async () => {
    httpMock.expectOne(`${environment.apiUrl}/Restaurant/mine`).flush([
      {
        id: 10,
        name: 'Spice House',
        description: '',
        address: 'MG Road',
        phoneNumber: '9876543210',
        imageUrl: '',
        isActive: true,
        isFeatured: false,
        openingTime: '09:00',
        closingTime: '22:00',
        isOpenNow: true,
        deliveryCharge: 40,
        minimumOrder: 0,
        rating: 4.5,
        reviewCount: 12,
        createdAt: new Date()
      }
    ]);

    httpMock.expectOne(`${environment.apiUrl}/Order/owner`).flush([
      {
        id: 1,
        userId: 5,
        customerName: 'Asha',
        restaurantId: 10,
        restaurantName: 'Spice House',
        deliveryAddress: 'BTM',
        phoneNumber: '9888888888',
        paymentMethod: 'UPI',
        totalAmount: 450,
        status: 'Delivered',
        paymentStatus: 'Success',
        createdAt: new Date(),
        items: [{ menuItemId: 101, name: 'Paneer Tikka', quantity: 2, unitPrice: 225, totalPrice: 450 }]
      },
      {
        id: 2,
        userId: 6,
        customerName: 'Ravi',
        restaurantId: 10,
        restaurantName: 'Spice House',
        deliveryAddress: 'HSR',
        phoneNumber: '9777777777',
        paymentMethod: 'UPI',
        totalAmount: 900,
        status: 'Cancelled',
        paymentStatus: 'Refund Pending',
        createdAt: new Date(),
        items: [{ menuItemId: 102, name: 'Cancelled Biryani', quantity: 10, unitPrice: 90, totalPrice: 900 }]
      },
      {
        id: 3,
        userId: 7,
        customerName: 'Neha',
        restaurantId: 10,
        restaurantName: 'Spice House',
        deliveryAddress: 'Indiranagar',
        phoneNumber: '9666666666',
        paymentMethod: 'Card',
        totalAmount: 300,
        status: 'Pending',
        paymentStatus: 'Pending',
        createdAt: new Date(),
        items: [{ menuItemId: 101, name: 'Paneer Tikka', quantity: 1, unitPrice: 300, totalPrice: 300 }]
      }
    ]);

    await fixture.whenStable();

    expect(component.revenue()).toBe(450);
    expect(component.popularItems().some(i => i.name === 'Cancelled Biryani')).toBe(false);
    expect(component.popularItems()).toEqual([
      { name: 'Paneer Tikka', count: 3, restaurant: 'Spice House' }
    ]);
    const domText = fixture.nativeElement.textContent as string;
    expect(domText).toContain('₹450');
    expect(domText).toContain('Paneer Tikka');
  });
});
