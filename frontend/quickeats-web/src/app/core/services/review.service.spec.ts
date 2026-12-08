import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { ReviewService } from './review.service';
import { environment } from '../../../environments/environment';

describe('ReviewService', () => {
  let service: ReviewService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(ReviewService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('requests server-paged reviews with clamped bounds, search, and rating', () => {
    service.getPagedReviews(-1, 300, 'rating', false, '  biryani ', 5).subscribe();

    const req = httpMock.expectOne(r => r.url === `${environment.apiUrl}/Review/paged`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.get('pageSize')).toBe('100');
    expect(req.request.params.get('sortBy')).toBe('rating');
    expect(req.request.params.get('sortDesc')).toBe('false');
    expect(req.request.params.get('search')).toBe('biryani');
    expect(req.request.params.get('rating')).toBe('5');

    req.flush({ items: [], totalCount: 0, page: 1, pageSize: 100, totalPages: 0 });
  });

  it('fetches review summary counts and breakdown', () => {
    service.getReviewSummary().subscribe(sum => {
      expect(sum.totalReviews).toBe(30);
      expect(sum.averageRating).toBe(4.4);
    });

    const sumReq = httpMock.expectOne(`${environment.apiUrl}/Review/summary`);
    expect(sumReq.request.method).toBe('GET');
    sumReq.flush({
      totalReviews: 30,
      averageRating: 4.4,
      activeRestaurantsCount: 6,
      ratingCounts: { 5: 18, 4: 8, 3: 2, 2: 1, 1: 1 }
    });
  });
});
