import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { DashboardService } from './dashboard.service';
import { environment } from '../../../environments/environment';

describe('DashboardService', () => {
  let service: DashboardService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(DashboardService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('fetches admin overview from aggregate endpoint', () => {
    service.getAdminOverview().subscribe(ov => {
      expect(ov.totalOrders).toBe(50);
      expect(ov.totalRevenue).toBe(25000);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/Dashboard/admin-overview`);
    expect(req.request.method).toBe('GET');
    req.flush({
      totalRestaurants: 8,
      totalMenus: 45,
      totalOrders: 50,
      totalUsers: 30,
      totalRevenue: 25000,
      totalCustomers: 22,
      totalOwners: 5,
      totalDeliveryPartners: 3,
      statusBreakdown: { pending: 2, confirmed: 3, preparing: 1, ready: 1, outForDelivery: 2, delivered: 40, cancelled: 1 },
      recentOrders: [],
      topRestaurants: [],
      topDishes: []
    });
  });
});
