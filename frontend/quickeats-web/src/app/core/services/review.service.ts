import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../models/paged-result.model';
import { Review, CreateReviewRequest, EligibleReviewOrder, UpdateReviewRequest } from '../models/review.model';

export interface ReviewSummary {
  totalReviews: number;
  averageRating: number;
  activeRestaurantsCount: number;
  ratingCounts: { [star: number]: number };
}

@Injectable({
  providedIn: 'root'
})
export class ReviewService {
  private apiUrl = `${environment.apiUrl}/Review`;

  constructor(private http: HttpClient) {}

  // Get all Reviews across platform (Admin / Public)
  getReviews(): Observable<Review[]> {
    return this.http.get<Review[]>(this.apiUrl);
  }

  // Get paged Reviews from Backend
  getPagedReviews(
    page = 1,
    pageSize = 20,
    sortBy?: string,
    sortDesc = true,
    search?: string,
    rating?: number | null
  ): Observable<PagedResult<Review>> {
    const safePage = Math.max(1, page);
    const safePageSize = Math.min(100, Math.max(1, pageSize));
    let params = new HttpParams()
      .set('page', safePage)
      .set('pageSize', safePageSize)
      .set('sortDesc', sortDesc);
    if (sortBy) {
      params = params.set('sortBy', sortBy);
    }
    if (search && search.trim()) {
      params = params.set('search', search.trim());
    }
    if (rating !== undefined && rating !== null && rating >= 1 && rating <= 5) {
      params = params.set('rating', rating);
    }
    return this.http.get<PagedResult<Review>>(`${this.apiUrl}/paged`, { params });
  }

  // Get aggregate review summary & star breakdown (Admin only)
  getReviewSummary(): Observable<ReviewSummary> {
    return this.http.get<ReviewSummary>(`${this.apiUrl}/summary`);
  }

  // Get the public reviews shown on the Home page (approved/published reviews)
  getPublicReviews(limit?: number): Observable<Review[]> {
    const params = limit ? `?limit=${limit}` : '';
    return this.http.get<Review[]>(`${this.apiUrl}/public${params}`);
  }

  // Get all Reviews submitted by the currently logged-in Customer
  getMyReviews(): Observable<Review[]> {
    return this.http.get<Review[]>(`${this.apiUrl}/my`);
  }

  // Get delivered orders eligible for review by the currently logged-in Customer
  getEligibleOrders(): Observable<EligibleReviewOrder[]> {
    return this.http.get<EligibleReviewOrder[]>(`${this.apiUrl}/eligible-orders`);
  }

  // Get all Reviews of one Restaurant (Public)
  getReviewsByRestaurant(restaurantId: number): Observable<Review[]> {
    return this.http.get<Review[]>(`${this.apiUrl}/restaurant/${restaurantId}`);
  }

  // Get all Reviews for the currently authenticated Owner (Backend Isolated)
  getOwnerReviews(): Observable<Review[]> {
    return this.http.get<Review[]>(`${this.apiUrl}/owner`);
  }

  // Get average Rating of one Restaurant
  getAverageRating(restaurantId: number): Observable<number> {
    return this.http.get<number>(`${this.apiUrl}/restaurant/${restaurantId}/average`);
  }

  // Delete one Review (Admin or Author Customer)
  deleteReview(reviewId: number): Observable<{ message: string }> {
    return this.http.delete<{ message: string }>(`${this.apiUrl}/${reviewId}`);
  }

  // Update one Review (Author Customer only; backend enforces ownership)
  updateReview(reviewId: number, review: UpdateReviewRequest): Observable<{ message: string }> {
    const dto = {
      Rating: review.rating,
      Comment: review.comment
    };

    return this.http.put<{ message: string }>(`${this.apiUrl}/${reviewId}`, dto);
  }

  // Create a new Review
  addReview(review: CreateReviewRequest | Review): Observable<{ message: string }> {
    const dto = {
      RestaurantId: review.restaurantId,
      OrderId: review.orderId,
      Rating: review.rating,
      Comment: review.comment
    };

    return this.http.post<{ message: string }>(this.apiUrl, dto);
  }
}
