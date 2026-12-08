import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { SavedAddressService } from './saved-address.service';
import { environment } from '../../../environments/environment';

describe('SavedAddressService', () => {
  let service: SavedAddressService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(SavedAddressService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('calls saved address GET, POST, PUT, setDefault, and DELETE endpoints', () => {
    const addr: any = {
      addressId: 0,
      customerName: 'Asha',
      phoneNumber: '9876543210',
      houseNumber: '12B',
      area: 'MG Rd',
      landmark: '',
      city: 'Mumbai',
      state: 'MH',
      pincode: '400001',
      addressType: 'Home',
      isDefault: true
    };

    service.getAddresses().subscribe();
    expect(httpMock.expectOne(`${environment.apiUrl}/SavedAddress`).request.method).toBe('GET');

    service.addAddress(addr).subscribe();
    const postReq = httpMock.expectOne(`${environment.apiUrl}/SavedAddress`);
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.responseType).toBe('text');
    postReq.flush('Saved');

    service.updateAddress(5, addr).subscribe();
    const putReq = httpMock.expectOne(`${environment.apiUrl}/SavedAddress/5`);
    expect(putReq.request.method).toBe('PUT');
    putReq.flush('Updated');

    service.setDefaultAddress(5).subscribe();
    const defaultReq = httpMock.expectOne(`${environment.apiUrl}/SavedAddress/default/5`);
    expect(defaultReq.request.method).toBe('PUT');
    defaultReq.flush('Default updated');

    let status = 0;
    service.deleteAddress(5).subscribe({ error: err => (status = err.status) });
    const delReq = httpMock.expectOne(`${environment.apiUrl}/SavedAddress/5`);
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush('Forbidden', { status: 403, statusText: 'Forbidden' });
    expect(status).toBe(403);
  });
});
