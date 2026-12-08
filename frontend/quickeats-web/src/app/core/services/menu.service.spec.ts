import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { MenuService } from './menu.service';
import { environment } from '../../../environments/environment';

describe('MenuService', () => {
  let service: MenuService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(MenuService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('calls read endpoints with expected paths and query params', () => {
    service.getMenus().subscribe();
    httpMock.expectOne(`${environment.apiUrl}/Menu`).flush([]);

    service.getCategories().subscribe();
    httpMock.expectOne(`${environment.apiUrl}/Menu/categories`).flush([]);

    service.getTrendingDishes(5).subscribe();
    const trendingReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Menu/trending` && r.params.get('count') === '5');
    trendingReq.flush([]);

    service.getMenuByRestaurantId(10).subscribe();
    httpMock.expectOne(`${environment.apiUrl}/Menu/restaurant/10`).flush([]);

    service.getMenuById(7).subscribe();
    httpMock.expectOne(`${environment.apiUrl}/Menu/7`).flush({ id: 7 });
  });

  it('sends add, updateMenuData, toggle-availability, and delete requests cleanly', () => {
    const item: any = { id: 7, restaurantId: 10, name: 'Dosa', price: 120 };

    service.addMenu(item).subscribe();
    const postReq = httpMock.expectOne(`${environment.apiUrl}/Menu`);
    expect(postReq.request.method).toBe('POST');
    postReq.flush({ message: 'Added' });

    service.updateMenuData(7, { name: 'Masala Dosa', price: 140 } as any).subscribe();
    const putReq = httpMock.expectOne(`${environment.apiUrl}/Menu/7`);
    expect(putReq.request.method).toBe('PUT');
    expect(putReq.request.body.name).toBe('Masala Dosa');
    putReq.flush({ message: 'Updated' });

    service.toggleAvailability(7).subscribe();
    const patchReq = httpMock.expectOne(`${environment.apiUrl}/Menu/7/toggle-availability`);
    expect(patchReq.request.method).toBe('PATCH');
    patchReq.flush({ message: 'Toggled' });

    let errStatus = 0;
    service.deleteMenu(7).subscribe({ error: err => (errStatus = err.status) });
    const delReq = httpMock.expectOne(`${environment.apiUrl}/Menu/7`);
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush({ message: 'Not found' }, { status: 404, statusText: 'Not Found' });
    expect(errStatus).toBe(404);
  });
});
