import { Component, signal, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ToastrService } from 'ngx-toastr';
import { AuthService } from '../../core/services/auth.service';

@Component({
  selector: 'app-delivery-layout',
  standalone: true,
  imports: [CommonModule, RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './delivery-layout.html',
  styleUrl: './delivery-layout.scss',
})
export class DeliveryLayout implements OnInit {
  riderName = signal('Delivery Partner');

  constructor(
    private authService: AuthService,
    private router: Router,
    private toastr: ToastrService
  ) {}

  ngOnInit(): void {
    const storedName = localStorage.getItem('name');
    if (storedName) {
      this.riderName.set(storedName);
    }
  }

  logout(): void {
    this.authService.logout();
    this.toastr.info('Logged out successfully');
    this.router.navigate(['/login']);
  }
}
