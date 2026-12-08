import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { RiderDeliveriesComponent } from './rider-deliveries';
import { environment } from '../../../../environments/environment';

describe('RiderDeliveriesComponent', () => {
  let component: RiderDeliveriesComponent;
  let fixture: ComponentFixture<RiderDeliveriesComponent>;
  let httpMock: HttpTestingController;

  const sampleDeliveries = [
    {
      id: 1,
      orderId: 101,
      deliveryStatus: 'Assigned',
      customerName: 'Asha',
      restaurantName: 'Spice House',
      assignedAt: '2026-06-01T10:00:00Z'
    },
    {
      id: 2,
      orderId: 102,
      deliveryStatus: 'Picked Up',
      customerName: 'Ravi',
      restaurantName: 'Pizza Place',
      assignedAt: '2026-06-01T10:30:00Z'
    },
    {
      id: 3,
      orderId: 103,
      deliveryStatus: 'Delivered',
      customerName: 'Neha',
      restaurantName: 'Cafe',
      assignedAt: '2026-06-01T09:00:00Z'
    }
  ];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RiderDeliveriesComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(RiderDeliveriesComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    httpMock.verify();
  });

  it('filters out Delivered tasks, sorts active stages, and filters by stage tab', async () => {
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush(sampleDeliveries);
    await fixture.whenStable();

    expect(component.isLoading()).toBe(false);
    expect(component.filteredDeliveries().map(d => d.id)).toEqual([2, 1]); // Picked Up before Assigned; Delivered excluded
    expect(component.stats()).toEqual({ all: 2, assigned: 1, pickedUp: 1, outForDelivery: 0 });

    component.selectedTab.set('assigned');
    expect(component.filteredDeliveries().map(d => d.id)).toEqual([1]);
  });

  it('advances status via PUT /OrderDelivery/{id} and resets isUpdating on error', async () => {
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush(sampleDeliveries);
    await fixture.whenStable();

    const stopProp = vi.fn();
    const event = { stopPropagation: stopProp } as unknown as Event;
    const pickedUpTask = component.filteredDeliveries()[0];

    // API failure resets updating state without reload
    component.advanceStatus(pickedUpTask, event);
    expect(stopProp).toHaveBeenCalled();
    const failReq = httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/2`);
    expect(failReq.request.method).toBe('PUT');
    expect(failReq.request.body).toEqual({ DeliveryStatus: 'Out for Delivery' });
    failReq.flush({ message: 'Transition error' }, { status: 400, statusText: 'Bad Request' });
    expect(component.isUpdating()).toBeNull();
    httpMock.expectNone(`${environment.apiUrl}/OrderDelivery/partner`);

    // Success reloads active deliveries
    component.advanceStatus(pickedUpTask, event);
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/2`).flush({ message: 'Updated' });
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush([]);
    expect(component.isUpdating()).toBeNull();
  });

  it('handles load failure and retries cleanly', async () => {
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush({ message: 'Err' }, { status: 500, statusText: 'Error' });
    await fixture.whenStable();

    expect(component.loadError()).toBeTruthy();
    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/partner`).flush([]);
    expect(component.loadError()).toBe('');
  });
});
