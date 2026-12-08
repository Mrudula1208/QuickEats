import { Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';
// Injectable
// Tells Angular that this file is a Service
// and Angular can create this Service automatically.

import { HttpClient, HttpParams } from '@angular/common/http';
// HttpClient
// Used to send HTTP requests to the ASP.NET Core Backend.
//
// We use:
// GET    → read data
// POST   → create data
// PUT    → update data
// DELETE → delete data

import { Observable } from 'rxjs';
// Observable
// Represents data that will come from the Backend later.
//
// API calls take time,
// so the result does not come immediately.

import { Payment } from '../models/payment.model';
import { PagedResult } from '../models/paged-result.model';
// Payment
// Defines the structure of one Payment object.

export interface PaymentSummary {
  totalCount: number;
  totalAmount: number;
  successfulCount: number;
  pendingCount: number;
  failedCount: number;
}


@Injectable({

  // providedIn
  // Tells Angular where this Service should be available.

  // 'root'
  // Makes one shared instance of PaymentService
  // available throughout the application.

  providedIn: 'root'

})


export class PaymentService {


  // Backend API URL.
  //
  // private
  // Means this variable is used only
  // inside PaymentService.
  //
  // apiUrl
  // Variable name.
  //
  // =
  // Assigns the Backend URL to the variable.

  private apiUrl =
    `${environment.apiUrl}/Payment`;


  constructor(

    // private
    // Creates a private variable named http.

    // http
    // Variable name.

    // :
    // Separates variable name and type.

    // HttpClient
    // Type of the injected object.

    private http: HttpClient

  ) { }


  // Get all payments from Backend (Admin only).
  getPayments(): Observable<Payment[]> {

    return this.http.get<Payment[]>(
      this.apiUrl
    );

  }

  // Get paged payments from Backend (Admin only).
  getPagedPayments(
    page = 1,
    pageSize = 20,
    sortBy?: string,
    sortDesc = true,
    search?: string,
    status?: string,
    method?: string
  ): Observable<PagedResult<Payment>> {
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
    if (status && status !== 'All') {
      params = params.set('status', status);
    }
    if (method && method !== 'All') {
      params = params.set('method', method);
    }
    return this.http.get<PagedResult<Payment>>(`${this.apiUrl}/paged`, { params });
  }

  // Get aggregate payment ledger counts & totals (Admin only).
  getPaymentSummary(): Observable<PaymentSummary> {
    return this.http.get<PaymentSummary>(`${this.apiUrl}/summary`);
  }

  // Get payments for a specific user.
  getUserPayments(userId: number): Observable<Payment[]> {

    return this.http.get<Payment[]>(
      `${this.apiUrl}/user/${userId}`
    );

  }

  // Get the active/latest payment for a specific order.
  getPaymentByOrderId(orderId: number): Observable<Payment> {
    return this.http.get<Payment>(`${this.apiUrl}/order/${orderId}`);
  }


  // Create a new payment.
  addPayment(
    orderId: number,
    paymentMethod: string
  ): Observable<{ message: string; paymentStatus?: string; paymentMethod?: string; orderId?: number }> {

    // Object sent to Backend.
    // Property names must match
    // CreatePaymentDto in C#.
    const data = {
      OrderId: orderId,
      PaymentMethod: paymentMethod
    };

    // POST
    // Creates a new payment on Backend.
    return this.http.post<{ message: string; paymentStatus?: string; paymentMethod?: string; orderId?: number }>(
      this.apiUrl,
      data
    );

  }


  // Update Payment Status.
  updatePaymentStatus(
    paymentId: number,
    newStatus: string
  ): Observable<{ message: string }> {

    // Create the object that Backend expects.
    //
    // status
    // Must match the property expected
    // by UpdatePaymentStatusDto.

    const data = {

      PaymentStatus: newStatus

    };


    // Send PUT request to Backend.
    //
    // `${}`
    // Template literal.
    //
    // Allows us to insert paymentId
    // directly into the URL.
    //
    // Example:
    // paymentId = 5
    //
    // URL becomes:
    // /api/Payment/5

    return this.http.put<{ message: string }>(

      `${this.apiUrl}/${paymentId}`,

      data

    );

  }


  // Delete Payment.
  deletePayment(
    paymentId: number
  ): Observable<{ message: string }> {

    // Send DELETE request to Backend.
    //
    // Example:
    // paymentId = 5
    //
    // Backend URL:
    // /api/Payment/5

    return this.http.delete<{ message: string }>(

      `${this.apiUrl}/${paymentId}`

    );

  }

}
