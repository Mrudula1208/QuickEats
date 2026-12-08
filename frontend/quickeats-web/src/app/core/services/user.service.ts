import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { PagedResult } from '../models/paged-result.model';
import { UserModel } from '../models/user.model';
import { environment } from '../../../environments/environment';

export interface UserSummary {
  total: number;
  customers: number;
  owners: number;
  admins: number;
}

@Injectable({
  providedIn: 'root'
})
export class UserService {

  private apiUrl = `${environment.apiUrl}/User`;

  constructor(private http: HttpClient) {}

  getUsers(): Observable<UserModel[]> {
    return this.http.get<UserModel[]>(this.apiUrl);
  }

  getPagedUsers(
    page = 1,
    pageSize = 20,
    sortBy?: string,
    sortDesc = true,
    search?: string,
    role?: string,
    isActive?: boolean | null
  ): Observable<PagedResult<UserModel>> {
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
    if (role && role !== 'All') {
      params = params.set('role', role);
    }
    if (isActive !== undefined && isActive !== null) {
      params = params.set('isActive', isActive);
    }
    return this.http.get<PagedResult<UserModel>>(`${this.apiUrl}/paged`, { params });
  }

  getUserSummary(): Observable<UserSummary> {
    return this.http.get<UserSummary>(`${this.apiUrl}/summary`);
  }

  // Get the profile of the currently logged in user.
  getCurrentUser(): Observable<UserModel> {
    return this.http.get<UserModel>(`${this.apiUrl}/me`);
  }

  // Update the profile of the currently logged in user.
  updateProfile(dto: { name: string; phoneNumber: string }): Observable<{ message: string }> {
    return this.http.put<{ message: string }>(`${this.apiUrl}/profile`, dto);
  }

  // Update the profile image of the currently logged in user.
  updateProfileImage(imageUrl: string): Observable<{ message: string }> {
    return this.http.put<{ message: string }>(`${this.apiUrl}/profile-image`, { profileImageUrl: imageUrl });
  }

  deleteUser(id: number): Observable<{ message: string }> {
    return this.http.delete<{ message: string }>(`${this.apiUrl}/${id}`);
  }
}
