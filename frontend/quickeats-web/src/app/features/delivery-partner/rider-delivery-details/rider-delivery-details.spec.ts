import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { RiderDeliveryDetailsComponent } from './rider-delivery-details';
import { environment } from '../../../../environments/environment';

describe('RiderDeliveryDetailsComponent', () => {
  let component: RiderDeliveryDetailsComponent;
  let fixture: ComponentFixture<RiderDeliveryDetailsComponent>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RiderDeliveryDetailsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ id: '25' })
            }
          }
        }
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(RiderDeliveryDetailsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('shows access denied or not found messages on 403/404 responses', async () => {
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/25`).flush(
      { message: 'Forbidden' },
      { status: 403, statusText: 'Forbidden' }
    );
    await fixture.whenStable();
    expect(component.isLoading()).toBe(false);
    expect(component.loadError()).toContain('Access Denied');

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/25`).flush(
      { message: 'Not Found' },
      { status: 404, statusText: 'Not Found' }
    );
    await fixture.whenStable();
    expect(component.loadError()).toContain('not found');
  });

  it('requires confirmation modal before Out for Delivery -> Delivered, handles update errors, and skips delivered tasks', async () => {
    httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/25`).flush({
      id: 25,
      orderId: 205,
      deliveryStatus: 'Out for Delivery',
      customerName: 'Asha',
      restaurantName: 'Spice House',
      deliveryAddress: 'BTM'
    });
    await fixture.whenStable();

    expect(component.currentStepIndex()).toBe(2);

    // Requesting advance on final step opens confirm modal instead of calling API
    component.requestAdvanceStatus();
    expect(component.showConfirmModal()).toBe(true);
    httpMock.expectNone(`${environment.apiUrl}/OrderDelivery/25`);

    // Cancel modal keeps state untouched
    component.cancelConfirmModal();
    expect(component.showConfirmModal()).toBe(false);

    // Confirm triggers PUT -> handles API error cleanly
    component.requestAdvanceStatus();
    component.confirmDelivered();
    const failPut = httpMock.expectOne(`${environment.apiUrl}/OrderDelivery/25`);
    expect(failPut.request.method).toBe('PUT');
    expect(failPut.request.body).toEqual({ DeliveryStatus: 'Delivered' });
    failPut.flush({ message: 'Payment pending' }, { status: 400, statusText: 'Bad Request' });
    expect(component.isUpdating()).toBe(false);

    // Already Delivered ignores requestAdvanceStatus cleanly without sending invalid transition
    component.delivery.set({
      ...(component.delivery()!),
      deliveryStatus: 'Delivered'
    });
    component.requestAdvanceStatus();
    httpMock.expectNone(`${environment.apiUrl}/OrderDelivery/25`);
  });
});
