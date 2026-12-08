import { Component, OnInit, signal, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { DeliveryService } from '../../../core/services/delivery.service';
import { AuthService } from '../../../core/services/auth.service';
import { OrderDeliveryResponse } from '../../../core/models/delivery.model';
import { ToastrService } from 'ngx-toastr';

@Component({
  selector: 'app-rider-profile',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './rider-profile.html',
  styleUrl: './rider-profile.scss'
})
export class RiderProfileComponent implements OnInit {
  riderName = signal(localStorage.getItem('name') || 'Delivery Partner');
  riderEmail = signal(localStorage.getItem('email') || 'rider@quickeats.com');
  riderRole = signal('Delivery Partner');

  deliveries = signal<OrderDeliveryResponse[]>([]);
  isLoading = signal(true);

  stats = computed(() => {
    const list = this.deliveries();
    const completed = list.filter(d => d.deliveryStatus.toLowerCase() === 'delivered');
    const active = list.filter(d => ['assigned', 'picked up', 'out for delivery'].includes(d.deliveryStatus.toLowerCase()));
    const totalDeliveredOrderValue = completed.reduce((sum, d) => sum + (d.totalAmount || 0), 0);

    return {
      totalTasks: list.length,
      completedCount: completed.length,
      activeCount: active.length,
      totalDeliveredOrderValue
    };
  });

  constructor(
    private deliveryService: DeliveryService,
    private authService: AuthService,
    private router: Router,
    private toastr: ToastrService
  ) {}

  ngOnInit(): void {
    this.loadStats();
  }

  loadStats(): void {
    this.isLoading.set(true);
    this.deliveryService.getPartnerDeliveries().subscribe({
      next: (data) => {
        this.deliveries.set(data || []);
        this.isLoading.set(false);
      },
      error: () => {
        this.isLoading.set(false);
      }
    });
  }

  logout(): void {
    this.authService.logout();
    this.toastr.info('Logged out successfully');
    this.router.navigate(['/login']);
  }
}
