import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { RiderHistoryComponent } from './rider-history';
import { environment } from '../../../../environments/environment';

describe('RiderHistoryComponent', () => {
  let component: RiderHistoryComponent;
  let fixture: ComponentFixture<RiderHistoryComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RiderHistoryComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(RiderHistoryComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('filters completed deliveries, computes totals, and supports search', async () => {
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush([
      {
        id: 1,
        orderId: 101,
        deliveryStatus: 'Delivered',
        customerName: 'Asha',
        restaurantName: 'Spice House',
        deliveryAddress: 'BTM',
        assignedAt: '2026-06-01T10:00:00Z',
        deliveredAt: '2026-06-01T11:00:00Z',
        totalAmount: 450
      },
      {
        id: 2,
        orderId: 102,
        deliveryStatus: 'Assigned',
        customerName: 'Ravi',
        restaurantName: 'Pizza Place',
        deliveryAddress: 'HSR',
        assignedAt: '2026-06-02T10:00:00Z',
        totalAmount: 300
      },
      {
        id: 3,
        orderId: 103,
        deliveryStatus: 'Delivered',
        customerName: 'Neha',
        restaurantName: 'Cafe Coffee',
        deliveryAddress: 'Koramangala',
        assignedAt: '2026-06-03T10:00:00Z',
        deliveredAt: '2026-06-03T11:30:00Z',
        totalAmount: 250
      }
    ]);

    await fixture.whenStable();

    expect(component.isLoading()).toBe(false);
    expect(component.completedDeliveries().map(d => d.id)).toEqual([3, 1]); // Most recently delivered first
    expect(component.stats()).toEqual({ totalCount: 2, totalAmount: 700 });

    component.searchText.set('koramangala');
    expect(component.completedDeliveries().map(d => d.id)).toEqual([3]);
  });

  it('renders empty state cleanly when no completed deliveries exist and handles errors', async () => {
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush([
      { id: 5, orderId: 205, deliveryStatus: 'Assigned', assignedAt: '2026-06-01T10:00:00Z' }
    ]);
    await fixture.whenStable();

    expect(component.completedDeliveries().length).toBe(0);
    expect(component.stats()).toEqual({ totalCount: 0, totalAmount: 0 });
    expect(fixture.nativeElement.textContent).toContain('No Completed Deliveries Yet');

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush(
      { message: 'Server error' },
      { status: 500, statusText: 'Server Error' }
    );
    await fixture.whenStable();
    expect(component.loadError()).toContain('Could not load delivery history');
  });
});
