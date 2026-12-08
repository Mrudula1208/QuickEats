import { Injectable } from '@angular/core';
import { OrderModel, CreateOrderDto, OrderActionResponse } from '../models/order.model';
import { PagedResult } from '../models/paged-result.model';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface OrderSummary {
  total: number;
  pending: number;
  delivered: number;
  revenue: number;
}

@Injectable({
  providedIn: 'root'
})
export class OrderService {

  // Backend Order API URL.
  private apiUrl = `${environment.apiUrl}/Order`;

  constructor(private http: HttpClient) { }

  // Create a new order on the Backend.
  // The Backend returns the new order id.
  createOrder(dto: CreateOrderDto): Observable<number> {

    // POST
    // Sends the order to ASP.NET Core.
    return this.http.post<number>(this.apiUrl, dto);

  }

  // Get all orders of one customer.
  getUserOrders(userId: number): Observable<OrderModel[]> {

    return this.http.get<OrderModel[]>(`${this.apiUrl}/user/${userId}`);

  }

  // Get one order by id.
  getOrderById(id: number): Observable<OrderModel> {

    return this.http.get<OrderModel>(`${this.apiUrl}/${id}`);

  }

  // Get all orders (used by Admin / Owner).
  getAllOrdersApi(): Observable<OrderModel[]> {

    return this.http.get<OrderModel[]>(this.apiUrl);

  }

  // Get paged orders (Admin only).
  getPagedOrdersApi(
    page = 1,
    pageSize = 20,
    sortBy?: string,
    sortDesc = true,
    search?: string,
    status?: string
  ): Observable<PagedResult<OrderModel>> {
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
    if (status && status.toLowerCase() !== 'all') {
      params = params.set('status', status);
    }
    return this.http.get<PagedResult<OrderModel>>(`${this.apiUrl}/paged`, { params });
  }

  // Get aggregate order counts and volume (Admin only).
  getOrderSummary(): Observable<OrderSummary> {
    return this.http.get<OrderSummary>(`${this.apiUrl}/summary`);
  }

  // Get orders for the Owner's own restaurants.
  getOwnerOrders(): Observable<OrderModel[]> {

    return this.http.get<OrderModel[]>(`${this.apiUrl}/owner`);

  }

  // Update the status of one order (Owner of the order's restaurant ONLY).
  // Owners can only set: Confirmed, Preparing, Ready for Pickup, Cancelled(Pending only).
  updateOrderStatusApi(id: number, status: string): Observable<OrderActionResponse> {

    return this.http.put<OrderActionResponse>(`${this.apiUrl}/${id}`, { status: status });

  }

  // Admin cancels an order (only while Pending or Confirmed).
  adminCancelOrder(id: number): Observable<OrderActionResponse> {

    return this.http.post<OrderActionResponse>(`${this.apiUrl}/${id}/admin-cancel`, {});

  }

  // Admin emergency override - requires a reason; recorded in the audit log.
  adminOverride(id: number, status: string, reason: string): Observable<OrderActionResponse> {

    return this.http.post<OrderActionResponse>(`${this.apiUrl}/${id}/override`, { status, reason });

  }

  // Delete one order (used by Admin).
  deleteOrderApi(id: number): Observable<OrderActionResponse> {

    return this.http.delete<OrderActionResponse>(`${this.apiUrl}/${id}`);

  }

  // Cancel an order (used by Customer).
  // Only allowed when status is "Pending" or "Confirmed".
  cancelOrder(id: number): Observable<OrderActionResponse> {

    return this.http.patch<OrderActionResponse>(`${this.apiUrl}/${id}/cancel`, {});

  }

}
