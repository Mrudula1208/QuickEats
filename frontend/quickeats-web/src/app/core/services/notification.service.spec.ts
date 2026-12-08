import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { NotificationService } from './notification.service';
import { environment } from '../../../environments/environment';

describe('NotificationService', () => {
  let service: NotificationService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    service = TestBed.inject(NotificationService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('calls notification fetch, unread count, read, delete, and clear endpoints', () => {
    let listLen = 0;
    service.getNotifications().subscribe(list => (listLen = list.length));
    httpMock.expectOne(`${environment.apiUrl}/Notification`).flush([{ notificationId: 1, title: 'Hi' }]);
    expect(listLen).toBe(1);

    let unread = 0;
    service.getUnreadCount().subscribe(count => (unread = count));
    httpMock.expectOne(`${environment.apiUrl}/Notification/unread-count`).flush(3);
    expect(unread).toBe(3);

    service.markAsRead(1).subscribe();
    const readReq = httpMock.expectOne(`${environment.apiUrl}/Notification/1`);
    expect(readReq.request.method).toBe('PUT');
    expect(readReq.request.responseType).toBe('text');
    readReq.flush('Marked as read');

    service.markAllAsRead().subscribe();
    const markAllReq = httpMock.expectOne(`${environment.apiUrl}/Notification/mark-all`);
    expect(markAllReq.request.method).toBe('PUT');
    markAllReq.flush('Done');

    service.deleteNotification(1).subscribe();
    const delReq = httpMock.expectOne(`${environment.apiUrl}/Notification/1`);
    expect(delReq.request.method).toBe('DELETE');
    delReq.flush('Deleted');

    let status = 0;
    service.clearAll().subscribe({ error: err => (status = err.status) });
    const clearReq = httpMock.expectOne(`${environment.apiUrl}/Notification/clear`);
    expect(clearReq.request.method).toBe('DELETE');
    clearReq.flush('Error', { status: 500, statusText: 'Server Error' });
    expect(status).toBe(500);
  });
});
