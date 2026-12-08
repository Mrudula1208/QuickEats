import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { RestaurantService } from './restaurant.service';
import { environment } from '../../../environments/environment';

describe('RestaurantService', () => {
  let service: RestaurantService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(RestaurantService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('queries featured, recommended, nearby, owner, and single restaurant endpoints cleanly', () => {
    service.getRestaurants().subscribe();
    expect(httpMock.expectOne(`${environment.apiUrl}/Restaurant`).request.method).toBe('GET');

    service.getFeaturedRestaurants(4).subscribe();
    const featuredReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Restaurant/featured` && r.params.get('count') === '4');
    expect(featuredReq.request.method).toBe('GET');
    featuredReq.flush([]);

    service.getRecommendedRestaurants(8).subscribe();
    const recReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Restaurant/recommended` && r.params.get('count') === '8');
    recReq.flush([]);

    service.getNearbyRestaurants(19.07, 72.87, 10, 5).subscribe();
    const nearbyReq = httpMock.expectOne(r =>
      r.url === `${environment.apiUrl}/Restaurant/nearby` &&
      r.params.get('latitude') === '19.07' &&
      r.params.get('longitude') === '72.87' &&
      r.params.get('radiusKm') === '10' &&
      r.params.get('count') === '5'
    );
    nearbyReq.flush([]);

    service.getMyRestaurants().subscribe();
    httpMock.expectOne(`${environment.apiUrl}/Restaurant/mine`).flush([]);

    service.getRestaurantById(12).subscribe();
    httpMock.expectOne(`${environment.apiUrl}/Restaurant/12`).flush({ id: 12 });
  });

  it('sends create, update, toggle-status, delete requests and propagates errors', () => {
    const rest: any = { id: 12, name: 'Spice House', address: 'MG Rd', phoneNumber: '9876543210' };

    service.addRestaurant(rest).subscribe();
    const addReq = httpMock.expectOne(`${environment.apiUrl}/Restaurant`);
    expect(addReq.request.method).toBe('POST');
    expect(addReq.request.body).toEqual(rest);
    addReq.flush({ message: 'Created' });

    service.updateRestaurant(rest).subscribe();
    const putReq = httpMock.expectOne(`${environment.apiUrl}/Restaurant/12`);
    expect(putReq.request.method).toBe('PUT');
    putReq.flush({ message: 'Updated' });

    service.toggleStatus(12).subscribe();
    const patchReq = httpMock.expectOne(`${environment.apiUrl}/Restaurant/12/toggle-status`);
    expect(patchReq.request.method).toBe('PATCH');
    patchReq.flush({ message: 'Toggled' });

    let status = 0;
    service.deleteRestaurant(12).subscribe({ error: err => (status = err.status) });
    const delReq = httpMock.expectOne(`${environment.apiUrl}/Restaurant/12`);
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush({ message: 'Forbidden' }, { status: 403, statusText: 'Forbidden' });
    expect(status).toBe(403);
  });
});
