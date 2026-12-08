import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { NotificationModel } from '../models/notification.model';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class NotificationService {

  private apiUrl = `${environment.apiUrl}/Notification`;

  constructor(
    private http: HttpClient
  ) { }

  getNotifications(): Observable<NotificationModel[]> {
    return this.http.get<NotificationModel[]>(this.apiUrl);
  }

  getUnreadCount(): Observable<number> {
    return this.http.get<number>(`${this.apiUrl}/unread-count`);
  }

  markAsRead(notificationId: number): Observable<string> {
    return this.http.put(`${this.apiUrl}/${notificationId}`, {}, { responseType: 'text' });
  }

  markAllAsRead(): Observable<string> {
    return this.http.put(`${this.apiUrl}/mark-all`, {}, { responseType: 'text' });
  }

  deleteNotification(notificationId: number): Observable<string> {
    return this.http.delete(`${this.apiUrl}/${notificationId}`, { responseType: 'text' });
  }

  clearAll(): Observable<string> {
    return this.http.delete(`${this.apiUrl}/clear`, { responseType: 'text' });
  }

}
