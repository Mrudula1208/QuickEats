import { Injectable, inject } from '@angular/core';
import { Router } from '@angular/router';
import { environment } from '../../../environments/environment';
import { HttpClient } from '@angular/common/http';
import { Register } from '../models/register.model';
import { Login } from '../models/login.model';
import { AuthResponse } from '../models/auth-response.model';
import { clearAuthStorage, getRoleFromToken, getUserIdFromToken, isSafeReturnUrl, isTokenExpired } from '../utils/jwt.util';
import { ProfileService } from './profile.service';
import { CheckoutDataService } from './checkout-data.service';
import { Observable } from 'rxjs';

@Injectable({
  providedIn: 'root'
})
export class AuthService {

  private apiUrl = `${environment.apiUrl}/Auth`;
  private router = inject(Router);
  private profileService = inject(ProfileService, { optional: true });
  private checkoutDataService = inject(CheckoutDataService, { optional: true });
  private isHandlingUnauthorized = false;

  constructor(private http: HttpClient) { }

  register(user: Register): Observable<{ message: string; pendingApproval?: boolean }> {
    return this.http.post<{ message: string; pendingApproval?: boolean }>(
      `${this.apiUrl}/register`,
      user
    );
  }

  login(user: Login): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(
      `${this.apiUrl}/login`,
      user
    );
  }

  setSession(response: AuthResponse): void {
    this.isHandlingUnauthorized = false;
    if (typeof localStorage === 'undefined') {
      return;
    }

    localStorage.setItem('token', response.token);
    localStorage.setItem('userId', String(response.id));
    localStorage.setItem('name', response.name);
    localStorage.setItem('email', response.email);
    localStorage.setItem('role', response.role);
    localStorage.setItem('profileImageUrl', response.profileImageUrl || '');
    this.profileService?.loadFromStorage();
  }

  saveToken(token: string): void {
    if (typeof localStorage === 'undefined') {
      return;
    }
    localStorage.setItem('token', token);
  }

  getToken(): string | null {
    if (typeof localStorage === 'undefined') {
      return null;
    }
    return localStorage.getItem('token');
  }

  logout(): void {
    clearAuthStorage();
    this.profileService?.reset();
    this.checkoutDataService?.reset();
    this.isHandlingUnauthorized = false;
  }

  handleUnauthorized(returnUrl?: string): boolean {
    if (this.isHandlingUnauthorized) {
      return false;
    }

    this.isHandlingUnauthorized = true;
    clearAuthStorage();
    this.profileService?.reset();
    this.checkoutDataService?.reset();

    const safeUrl = isSafeReturnUrl(returnUrl) ? returnUrl!.trim() : null;
    const navPromise = safeUrl
      ? this.router.navigate(['/login'], { queryParams: { returnUrl: safeUrl } })
      : this.router.navigate(['/login']);

    navPromise.finally(() => {
      this.isHandlingUnauthorized = false;
    });

    return true;
  }

  isLoggedIn(): boolean {
    const token = this.getToken();
    if (!token) {
      return false;
    }
    if (isTokenExpired(token)) {
      this.logout();
      return false;
    }
    return true;
  }

  getRole(): string {
    const token = this.getToken();
    if (!token || isTokenExpired(token)) {
      return '';
    }
    return getRoleFromToken(token);
  }

  getUserId(): number | null {
    const token = this.getToken();
    if (!token || isTokenExpired(token)) {
      return null;
    }
    return getUserIdFromToken(token);
  }

}

