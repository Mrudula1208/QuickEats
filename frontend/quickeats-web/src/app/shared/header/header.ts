import { Component, signal, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, RouterLinkActive, Router, NavigationEnd } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AuthService } from '../../core/services/auth.service';
import { CartService } from '../../core/services/cart.service';
import { NotificationService } from '../../core/services/notification.service';
import { Subscription, filter } from 'rxjs';

@Component({
  selector: 'app-header',
  standalone: true,
  imports: [CommonModule, RouterLink, RouterLinkActive, FormsModule],
  templateUrl: './header.html',
  styleUrl: './header.scss',
})
export class HeaderComponent implements OnInit, OnDestroy {

  isLoggedIn = signal(false);
  userName = signal('');
  isCustomer = signal(false);
  mobileMenuOpen = false;
  unreadCount = signal(0);
  isHomePage = signal(false);
  searchQuery = '';

  private routerSub?: Subscription;

  constructor(
    private authService: AuthService,
    private cartService: CartService,
    private notificationService: NotificationService,
    private router: Router
  ) {
    this.checkAuth();
    this.checkRoute();
  }

  ngOnInit(): void {
    this.routerSub = this.router.events
      .pipe(filter(e => e instanceof NavigationEnd))
      .subscribe(() => {
        this.checkRoute();
        this.checkAuth();
      });
  }

  ngOnDestroy(): void {
    this.routerSub?.unsubscribe();
  }

  private checkAuth(): void {
    const loggedIn = this.authService.isLoggedIn();
    this.isLoggedIn.set(loggedIn);
    if (loggedIn) {
      const name = typeof localStorage !== 'undefined' ? (localStorage.getItem('name') || '') : '';
      this.userName.set(name);
      this.isCustomer.set(this.authService.getRole() === 'Customer');
      this.loadUnreadCount();
    } else {
      this.userName.set('');
      this.isCustomer.set(false);
      this.unreadCount.set(0);
    }
  }

  private checkRoute(): void {
    this.isHomePage.set(this.router.url === '/' || this.router.url === '/landing/page');
  }

  loadUnreadCount(): void {
    this.notificationService.getUnreadCount().subscribe({
      next: (count: number) => { this.unreadCount.set(count); },
      error: () => {}
    });
  }

  getCartCount(): number {
    return this.cartService.cartItems().length;
  }

  toggleMobileMenu(): void {
    this.mobileMenuOpen = !this.mobileMenuOpen;
  }

  closeMobileMenu(): void {
    this.mobileMenuOpen = false;
  }

  logout(): void {
    this.authService.logout();
    this.isLoggedIn.set(false);
    this.userName.set('');
    this.isCustomer.set(false);
    this.unreadCount.set(0);
    this.closeMobileMenu();
    this.router.navigate(['/']);
  }

  onSearch(): void {
    if (this.searchQuery.trim()) {
      this.router.navigate(['/restaurants'], { queryParams: { search: this.searchQuery } });
      this.searchQuery = '';
      this.closeMobileMenu();
    }
  }
}
