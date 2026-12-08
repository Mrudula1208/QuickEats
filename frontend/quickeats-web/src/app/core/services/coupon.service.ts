import { Injectable } from '@angular/core';
import { environment } from '../../../environments/environment';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { CouponModel, CouponDto } from '../models/coupon.model';

@Injectable({
  providedIn: 'root'
})
export class CouponService {

  private apiUrl = `${environment.apiUrl}/Coupon`;

  constructor(private http: HttpClient) { }

  getCoupons(): Observable<CouponModel[]> {
    return this.http.get<CouponModel[]>(this.apiUrl);
  }

  createCoupon(coupon: CouponDto): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(this.apiUrl, coupon);
  }

  updateCoupon(id: number, coupon: CouponDto): Observable<{ message: string }> {
    return this.http.put<{ message: string }>(`${this.apiUrl}/${id}`, coupon);
  }

  deleteCoupon(id: number): Observable<{ message: string }> {
    return this.http.delete<{ message: string }>(`${this.apiUrl}/${id}`);
  }

  getCouponByCode(enteredCouponCode: string): Observable<CouponModel> {
    return this.http.get<CouponModel>(`${this.apiUrl}/${enteredCouponCode}`);
  }
}
