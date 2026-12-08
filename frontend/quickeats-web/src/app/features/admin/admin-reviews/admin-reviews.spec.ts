import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { provideToastr } from 'ngx-toastr';

import { AdminReviews } from './admin-reviews';
import { environment } from '../../../../environments/environment';

describe('AdminReviews', () => {
  let component: AdminReviews;
  let fixture: ComponentFixture<AdminReviews>;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AdminReviews],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        provideToastr()
      ]
    }).compileComponents();

    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AdminReviews);
    component = fixture.componentInstance;
    fixture.detectChanges();

    httpMock.expectOne(`${environment.apiUrl}/Review/summary`).flush({
      totalReviews: 12,
      averageRating: 4.5,
      activeRestaurantsCount: 4,
      ratingCounts: { 5: 8, 4: 2, 3: 1, 2: 1, 1: 0 }
    });

    const pagedReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Review/paged`);
    expect(pagedReq.request.params.get('page')).toBe('1');
    expect(pagedReq.request.params.get('pageSize')).toBe('10');
    pagedReq.flush({
      items: [
        {
          id: 5,
          customerId: 2,
          customerName: 'Asha',
          restaurantId: 3,
          restaurantName: 'Spice Hub',
          rating: 5,
          comment: 'Tasty!',
          createdAt: '2026-01-01T00:00:00Z'
        }
      ],
      totalCount: 12,
      page: 1,
      pageSize: 10,
      totalPages: 2
    });

    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should create and load paged reviews and summary without unpaged GET /api/Review', () => {
    expect(component).toBeTruthy();
    expect(component.totalReviews()).toBe(12);
    expect(component.averageRating()).toBe(4.5);
    expect(component.totalCount()).toBe(12);
    expect(component.totalPages()).toBe(2);
    expect(component.reviews().length).toBe(1);
    httpMock.expectNone(`${environment.apiUrl}/Review`);
  });

  it('resets to page 1 on rating/search change and cancels stale requests', () => {
    component.goToPage(2);
    const page2Req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Review/paged` && r.params.get('page') === '2');

    component.setRatingFilter(5);
    expect(page2Req.cancelled).toBe(true);

    const ratingReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Review/paged` && r.params.get('rating') === '5');
    expect(ratingReq.request.params.get('page')).toBe('1');
    ratingReq.flush({ items: [], totalCount: 8, page: 1, pageSize: 10, totalPages: 1 });

    component.onSearchChange('Spice');
    const searchReq = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Review/paged` && r.params.get('search') === 'Spice');
    expect(searchReq.request.params.get('page')).toBe('1');
    searchReq.flush({ items: [], totalCount: 2, page: 1, pageSize: 10, totalPages: 1 });
  });

  it('sets error state and retries cleanly', () => {
    component.goToPage(2);
    httpMock.expectOne(r => r.url === `${environment.apiUrl}/Review/paged`)
      .flush('Server Error', { status: 500, statusText: 'Error' });

    expect(component.loadError()).toBeTruthy();
    expect(component.isLoading()).toBe(false);

    component.retry();
    httpMock.expectOne(`${environment.apiUrl}/Review/summary`).flush({
      totalReviews: 12, averageRating: 4.5, activeRestaurantsCount: 4, ratingCounts: { 5: 8, 4: 2, 3: 1, 2: 1, 1: 0 }
    });
    httpMock.expectOne(r => r.url === `${environment.apiUrl}/Review/paged`).flush({ items: [], totalCount: 12, page: 2, pageSize: 10, totalPages: 2 });
    expect(component.loadError()).toBe('');
  });

  it('refreshes current page and summary after review deletion', () => {
    const originalConfirm = window.confirm;
    window.confirm = () => true;
    try {
      component.deleteReview(5);
      const delReq = httpMock.expectOne(`${environment.apiUrl}/Review/5`);
      expect(delReq.request.method).toBe('DELETE');
      delReq.flush({ message: 'Deleted' });

      httpMock.expectOne(`${environment.apiUrl}/Review/summary`).flush({
        totalReviews: 11, averageRating: 4.4, activeRestaurantsCount: 4, ratingCounts: { 5: 7, 4: 2, 3: 1, 2: 1, 1: 0 }
      });
      httpMock.expectOne(r => r.url === `${environment.apiUrl}/Review/paged`).flush({ items: [], totalCount: 11, page: 1, pageSize: 10, totalPages: 2 });
    } finally {
      window.confirm = originalConfirm;
    }
  });
});
