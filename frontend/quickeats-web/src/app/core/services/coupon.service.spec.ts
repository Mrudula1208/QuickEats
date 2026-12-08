import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { CouponService } from './coupon.service';
import { environment } from '../../../environments/environment';

describe('CouponService', () => {
  let service: CouponService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(CouponService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('executes coupon CRUD and code lookup endpoints cleanly', () => {
    service.getCoupons().subscribe();
    httpMock.expectOne(`${environment.apiUrl}/Coupon`).flush([]);

    let lookupCode = '';
    service.getCouponByCode('SAVE50').subscribe(res => (lookupCode = res.couponCode));
    httpMock.expectOne(`${environment.apiUrl}/Coupon/SAVE50`).flush({ couponId: 1, couponCode: 'SAVE50' });
    expect(lookupCode).toBe('SAVE50');

    const dto: any = { couponCode: 'NEW20', discountAmount: 20, minimumOrderAmount: 100 };
    service.createCoupon(dto).subscribe();
    const postReq = httpMock.expectOne(`${environment.apiUrl}/Coupon`);
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body).toEqual(dto);
    postReq.flush({ message: 'Created' });

    service.updateCoupon(1, dto).subscribe();
    const putReq = httpMock.expectOne(`${environment.apiUrl}/Coupon/1`);
    expect(putReq.request.method).toBe('PUT');
    putReq.flush({ message: 'Updated' });

    let errStatus = 0;
    service.deleteCoupon(99).subscribe({ error: err => (errStatus = err.status) });
    const delReq = httpMock.expectOne(`${environment.apiUrl}/Coupon/99`);
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush({ message: 'Not found' }, { status: 404, statusText: 'Not Found' });
    expect(errStatus).toBe(404);
  });
});
