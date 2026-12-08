import { Component, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { CommonModule } from '@angular/common';
import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-admin-nav',
  standalone: true,
  imports: [CommonModule, RouterLink, RouterLinkActive],
  templateUrl: './admin-nav.html',
  styleUrl: './admin-nav.scss'
})
export class AdminNavComponent {
  mobileMenuOpen = signal(false);
  adminName = typeof localStorage !== 'undefined' ? localStorage.getItem('name') || 'Administrator' : 'Administrator';
  adminEmail = typeof localStorage !== 'undefined' ? localStorage.getItem('email') || 'admin@quickeats.com' : 'admin@quickeats.com';

  constructor(private router: Router, private authService: AuthService) {}

  toggleMobileMenu(): void {
    this.mobileMenuOpen.update(v => !v);
  }

  closeMobileMenu(): void {
    this.mobileMenuOpen.set(false);
  }

  logout(): void {
    this.authService.logout();
    this.router.navigate(['/login']);
  }
}
