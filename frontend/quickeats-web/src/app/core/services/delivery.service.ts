import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../models/paged-result.model';
import { 
  Delivery, 
  OrderDeliveryResponse, 
  DeliveryPartnerSummary, 
  CreateDeliveryPartnerDto,
  CreateOrderDeliveryDto,
  DeliveryActionResponse,
  CreateDeliveryPartnerResponse,
  ToggleUserStatusResponse
} from '../models/delivery.model';

export interface OrderDeliverySummary {
  total: number;
  active: number;
  completed: number;
}

@Injectable({
  providedIn: 'root'
})
export class DeliveryService {
  private apiUrl = `${environment.apiUrl}/OrderDelivery`;

  constructor(private http: HttpClient) { }

  // Get all deliveries (Admin)
  getDeliveries(): Observable<OrderDeliveryResponse[]> {
    return this.http.get<OrderDeliveryResponse[]>(this.apiUrl);
  }

  // Get paged deliveries (Admin)
  getPagedDeliveries(
    page = 1,
    pageSize = 20,
    sortBy?: string,
    sortDesc = true,
    search?: string,
    status?: string
  ): Observable<PagedResult<OrderDeliveryResponse>> {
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
    return this.http.get<PagedResult<OrderDeliveryResponse>>(`${this.apiUrl}/paged`, { params });
  }

  // Get aggregate delivery status counts (Admin)
  getDeliverySummary(): Observable<OrderDeliverySummary> {
    return this.http.get<OrderDeliverySummary>(`${this.apiUrl}/summary`);
  }

  // Get deliveries assigned to the logged in Delivery Partner
  getPartnerDeliveries(): Observable<OrderDeliveryResponse[]> {
    return this.http.get<OrderDeliveryResponse[]>(`${this.apiUrl}/partner`);
  }

  // Get delivery by order ID
  getDeliveryByOrderId(orderId: number): Observable<OrderDeliveryResponse> {
    return this.http.get<OrderDeliveryResponse>(`${this.apiUrl}/order/${orderId}`);
  }

  // Get delivery by delivery ID
  getDeliveryById(id: number): Observable<OrderDeliveryResponse> {
    return this.http.get<OrderDeliveryResponse>(`${this.apiUrl}/${id}`);
  }

  // Assign or reassign a delivery partner to an order (Admin only)
  createDelivery(dto: CreateOrderDeliveryDto): Observable<DeliveryActionResponse> {
    const payload = {
      orderId: dto.orderId,
      deliveryPartnerId: dto.deliveryPartnerId
    };
    return this.http.post<DeliveryActionResponse>(this.apiUrl, payload);
  }

  // Assign delivery partner alias
  assignDeliveryPartner(orderId: number, deliveryPartnerId: number): Observable<DeliveryActionResponse> {
    return this.createDelivery({ orderId, deliveryPartnerId });
  }

  // Update delivery status (Delivery Partner or Admin)
  updateDeliveryStatus(deliveryId: number, newStatus: string): Observable<DeliveryActionResponse> {
    return this.http.put<DeliveryActionResponse>(`${this.apiUrl}/${deliveryId}`, {
      DeliveryStatus: newStatus
    });
  }

  // Get all delivery partners with metrics (Admin only)
  getDeliveryPartners(): Observable<DeliveryPartnerSummary[]> {
    return this.http.get<DeliveryPartnerSummary[]>(`${environment.apiUrl}/User/delivery-partners`);
  }

  // Create a new delivery partner account (Admin only)
  createDeliveryPartner(dto: CreateDeliveryPartnerDto): Observable<CreateDeliveryPartnerResponse> {
    const payload = {
      name: dto.name,
      email: dto.email,
      phoneNumber: dto.phoneNumber,
      password: dto.password
    };
    return this.http.post<CreateDeliveryPartnerResponse>(`${environment.apiUrl}/User/delivery-partner`, payload);
  }

  // Toggle active/inactive status for a user/delivery partner (Admin only)
  toggleUserStatus(userId: number): Observable<ToggleUserStatusResponse> {
    return this.http.patch<ToggleUserStatusResponse>(`${environment.apiUrl}/User/${userId}/toggle-status`, {});
  }

  // Delete delivery (Admin only)
  deleteDelivery(deliveryId: number): Observable<DeliveryActionResponse> {
    return this.http.delete<DeliveryActionResponse>(`${this.apiUrl}/${deliveryId}`);
  }
}
