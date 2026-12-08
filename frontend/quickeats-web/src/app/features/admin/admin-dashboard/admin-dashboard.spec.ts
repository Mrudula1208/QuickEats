import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { AdminDashboard } from './admin-dashboard';
import { environment } from '../../../../environments/environment';

describe('AdminDashboard', () => {
  let component: AdminDashboard;
  let fixture: ComponentFixture<AdminDashboard>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminDashboard],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminDashboard);
    component = fixture.componentInstance;
    fixture.detectChanges();

    const overviewReq = httpMock.expectOne(`${environment.apiUrl}/Dashboard/admin-overview`);
    overviewReq.flush({
      totalRestaurants: 4,
      totalMenus: 20,
      totalOrders: 10,
      totalUsers: 18,
      totalRevenue: 4500,
      totalCustomers: 12,
      totalOwners: 4,
      totalDeliveryPartners: 2,
      statusBreakdown: {
        pending: 1,
        confirmed: 2,
        preparing: 1,
        ready: 1,
        outForDelivery: 1,
        delivered: 3,
        cancelled: 1
      },
      recentOrders: [
        { id: 10, userId: 2, customerName: 'Asha', restaurantId: 1, restaurantName: 'Spice', totalAmount: 500, status: 'Delivered', createdAt: '2026-01-01T00:00:00Z' }
      ],
      topRestaurants: [
        { id: 1, name: 'Spice', orderCount: 5, revenue: 2500, rating: 4.8, imageUrl: '' }
      ],
      topDishes: [
        { name: 'Biryani', orderCount: 7, revenue: 2100, restaurantName: 'Spice' }
      ]
    });

    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should create and load aggregate overview without fetching full collections', () => {
    expect(component).toBeTruthy();
    expect(component.totalOrdersCount()).toBe(10);
    expect(component.totalRestaurantsCount()).toBe(4);
    expect(component.totalMenusCount()).toBe(20);
    expect(component.totalCustomers()).toBe(12);
    expect(component.totalOwners()).toBe(4);
    expect(component.totalDeliveryPartners()).toBe(2);
    expect(component.totalRevenue()).toBe(4500);
    expect(component.recentOrders().length).toBe(1);
    expect(component.topRestaurants().length).toBe(1);
    expect(component.topDishes().length).toBe(1);

    httpMock.expectNone(`${environment.apiUrl}/Order`);
    httpMock.expectNone(`${environment.apiUrl}/User`);
    httpMock.expectNone(`${environment.apiUrl}/Restaurant`);
    httpMock.expectNone(`${environment.apiUrl}/Menu`);
  });

  it('sets error state on failure and retries loading overview cleanly', () => {
    component.loadDashboardData();
    const failReq = httpMock.expectOne(`${environment.apiUrl}/Dashboard/admin-overview`);
    failReq.flush('Error', { status: 500, statusText: 'Server Error' });
    expect(component.loadError()).toBeTruthy();
    expect(component.isLoading()).toBe(false);

    component.loadDashboardData();
    const okReq = httpMock.expectOne(`${environment.apiUrl}/Dashboard/admin-overview`);
    okReq.flush({
      totalRestaurants: 1, totalMenus: 2, totalOrders: 3, totalUsers: 4, totalRevenue: 100,
      totalCustomers: 2, totalOwners: 1, totalDeliveryPartners: 1,
      statusBreakdown: { pending: 0, confirmed: 0, preparing: 0, ready: 0, outForDelivery: 0, delivered: 3, cancelled: 0 },
      recentOrders: [], topRestaurants: [], topDishes: []
    });
    expect(component.loadError()).toBe('');
    expect(component.totalRevenue()).toBe(100);
  });

  it('excludes cancelled and unpaid online orders from totalRevenue', () => {
    component.overview.set(null);
    component.orders.set([
      {
        id: 1, userId: 1, customerName: 'Cust 1', restaurantId: 1, restaurantName: 'R1', deliveryAddress: 'Addr',
        phoneNumber: '9999999999', paymentMethod: 'Cash On Delivery', paymentStatus: 'Pending',
        totalAmount: 200, status: 'Confirmed', createdAt: new Date(), items: []
      },
      {
        id: 2, userId: 1, customerName: 'Cust 2', restaurantId: 1, restaurantName: 'R1', deliveryAddress: 'Addr',
        phoneNumber: '9999999999', paymentMethod: 'UPI', paymentStatus: 'Pending',
        totalAmount: 300, status: 'Pending', createdAt: new Date(), items: []
      },
      {
        id: 3, userId: 1, customerName: 'Cust 3', restaurantId: 1, restaurantName: 'R1', deliveryAddress: 'Addr',
        phoneNumber: '9999999999', paymentMethod: 'Card', paymentStatus: 'Failed',
        totalAmount: 400, status: 'Pending', createdAt: new Date(), items: []
      },
      {
        id: 4, userId: 1, customerName: 'Cust 4', restaurantId: 1, restaurantName: 'R1', deliveryAddress: 'Addr',
        phoneNumber: '9999999999', paymentMethod: 'UPI', paymentStatus: 'Success',
        totalAmount: 350, status: 'Delivered', createdAt: new Date(), items: []
      },
      {
        id: 5, userId: 1, customerName: 'Cust 5', restaurantId: 1, restaurantName: 'R1', deliveryAddress: 'Addr',
        phoneNumber: '9999999999', paymentMethod: 'UPI', paymentStatus: 'Success',
        totalAmount: 150, status: 'Cancelled', createdAt: new Date(), items: []
      }
    ]);

    expect(component.totalRevenue()).toBe(550);
  });
});

