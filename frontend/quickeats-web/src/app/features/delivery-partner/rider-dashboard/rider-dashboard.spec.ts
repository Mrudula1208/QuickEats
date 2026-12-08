import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { RiderDashboardComponent } from './rider-dashboard';
import { environment } from '../../../../environments/environment';

describe('RiderDashboardComponent', () => {
  let component: RiderDashboardComponent;
  let fixture: ComponentFixture<RiderDashboardComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-06-01T14:00:00'));
    localStorage.clear();
    localStorage.setItem('name', 'Rohit');

    await TestBed.configureTestingModule({
      imports: [RiderDashboardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(RiderDashboardComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
    httpMock.verify();
    localStorage.clear();
  });

  it('loads partner deliveries, prioritizes active mission, computes stats, and advances status', async () => {
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush([
      {
        id: 1,
        orderId: 101,
        deliveryStatus: 'Assigned',
        customerName: 'Asha',
        restaurantName: 'Spice House',
        assignedAt: '2026-06-01T13:00:00',
        totalAmount: 250
      },
      {
        id: 2,
        orderId: 102,
        deliveryStatus: 'Out for Delivery',
        customerName: 'Ravi',
        restaurantName: 'Pizza Place',
        assignedAt: '2026-06-01T13:30:00',
        totalAmount: 420
      },
      {
        id: 3,
        orderId: 103,
        deliveryStatus: 'Delivered',
        customerName: 'Neha',
        restaurantName: 'Cafe',
        assignedAt: '2026-06-01T10:00:00',
        deliveredAt: '2026-06-01T11:00:00',
        totalAmount: 180
      }
    ]);

    await fixture.whenStable();

    expect(component.isLoading()).toBe(false);
    expect(component.riderName()).toBe('Rohit');
    expect(component.greeting()).toBe('Good afternoon');
    expect(component.currentActiveDelivery()?.id).toBe(2); // Out for Delivery prioritized
    expect(component.stats()).toEqual({
      todayDeliveries: 3,
      assigned: 1,
      pickedUp: 0,
      outForDelivery: 1,
      delivered: 1
    });

    // Advance Assigned -> Picked Up
    component.advanceStatus(component.deliveries()[0]);
    const putReq = httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/1`);
    expect(putReq.request.method).toBe('PUT');
    expect(putReq.request.body).toEqual({ DeliveryStatus: 'Picked Up' });
    putReq.flush({ message: 'Updated' });

    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush([]);
    await fixture.whenStable();
    expect(component.isUpdating()).toBe(false);
  });

  it('sets error state on dashboard API failure and recovers on retry', async () => {
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush(
      { message: 'Failed' },
      { status: 500, statusText: 'Server Error' }
    );
    await fixture.whenStable();

    expect(component.isLoading()).toBe(false);
    expect(component.loadError()).toContain('Could not load deliveries');

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush([]);
    await fixture.whenStable();
    expect(component.loadError()).toBe('');
  });
});
