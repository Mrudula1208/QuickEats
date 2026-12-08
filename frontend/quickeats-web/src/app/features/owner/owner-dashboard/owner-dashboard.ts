import { Component, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { OwnerNavComponent } from '../../../shared/owner-nav/owner-nav';
import { RestaurantService } from '../../../core/services/restaurant.service';
import { OrderService } from '../../../core/services/order.service';
import { Restaurant } from '../../../core/models/restaurant.model';
import { OrderModel } from '../../../core/models/order.model';
import { ToastrService } from 'ngx-toastr';

@Component({
  selector: 'app-owner-dashboard',
  standalone: true,
  imports: [CommonModule, RouterLink, OwnerNavComponent],
  templateUrl: './owner-dashboard.html',
  styleUrl: './owner-dashboard.scss'
})
export class OwnerDashboardComponent {

  ownerName = typeof localStorage !== 'undefined' ? (localStorage.getItem('name') || 'Owner') : 'Owner';

  restaurants = signal<Restaurant[]>([]);
  orders = signal<OrderModel[]>([]);

  totalRestaurants = signal(0);
  totalOrders = signal(0);
  todayOrders = signal(0);
  pendingOrders = signal(0);
  revenue = signal(0);
  activeRestaurants = signal(0);

  recentOrders = signal<OrderModel[]>([]);
  popularItems = signal<{ name: string; count: number; restaurant: string }[]>([]);

  isLoading = signal(true);
  loadError = signal<string | null>(null);

  constructor(
    private restaurantService: RestaurantService,
    private orderService: OrderService,
    private toastr: ToastrService
  ) {
    this.loadData();
  }

  loadData(): void {
    this.isLoading.set(true);
    this.loadError.set(null);
    let restaurantDone = false;
    let ordersDone = false;

    const markDone = () => {
      if (restaurantDone && ordersDone) {
        this.isLoading.set(false);
      }
    };

    this.restaurantService.getMyRestaurants().subscribe({
      next: (data) => {
        this.restaurants.set(data);
        this.totalRestaurants.set(data.length);
        this.activeRestaurants.set(data.filter(r => r.isOpenNow).length);
        restaurantDone = true;
        markDone();
      },
      error: () => {
        this.loadError.set('Could not load your restaurant. Please try again.');
        restaurantDone = true;
        markDone();
      }
    });

    this.orderService.getOwnerOrders().subscribe({
      next: (data) => {
        this.orders.set(data);
        this.totalOrders.set(data.length);
        this.revenue.set(data
          .filter(o =>
            o.status?.toLowerCase() !== 'cancelled' &&
            (o.paymentMethod === 'Cash On Delivery' || o.paymentStatus === 'Success')
          )
          .reduce((sum, o) => sum + o.totalAmount, 0));

        const today = new Date();
        today.setHours(0, 0, 0, 0);
        this.todayOrders.set(data.filter(o => new Date(o.createdAt) >= today).length);
        this.pendingOrders.set(data.filter(o => o.status === 'Pending' || o.status === 'Confirmed').length);

        const sorted = [...data].sort((a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime());
        this.recentOrders.set(sorted.slice(0, 5));

        this.computePopularItems(data);
        ordersDone = true;
        markDone();
      },
      error: () => {
        this.loadError.set('Could not load your orders. Please try again.');
        ordersDone = true;
        markDone();
      }
    });
  }

  retry(): void {
    this.loadData();
  }

  // Primary restaurant associated with this owner (one owner = one restaurant).
  get mainRestaurant(): Restaurant | undefined {
    return this.restaurants()[0];
  }

  get mainRestaurantMenuLink(): string {
    const r = this.mainRestaurant;
    return r ? `/owner/menu/${r.id}` : '/owner/restaurants';
  }

  computePopularItems(orders: OrderModel[]): void {
    const itemCounts: { [key: string]: { count: number; restaurant: string } } = {};
    orders.forEach(order => {
      if ((order.status || '').toLowerCase() === 'cancelled') {
        return;
      }
      order.items?.forEach(item => {
        const key = item.name;
        if (!itemCounts[key]) {
          itemCounts[key] = { count: 0, restaurant: order.restaurantName };
        }
        itemCounts[key].count += item.quantity;
      });
    });
    this.popularItems.set(Object.entries(itemCounts)
      .map(([name, val]) => ({ name, count: val.count, restaurant: val.restaurant }))
      .sort((a, b) => b.count - a.count)
      .slice(0, 5));
  }

  getStatusClass(status: string): string {
    switch (status?.toLowerCase()) {
      case 'pending': return 'status-pending';
      case 'confirmed': return 'status-confirmed';
      case 'preparing': return 'status-preparing';
      case 'ready for pickup': case 'ready': return 'status-ready';
      case 'assigned': return 'status-assigned';
      case 'picked up': case 'pickedup': return 'status-picked';
      case 'out for delivery': case 'ondelivery': return 'status-out';
      case 'delivered': return 'status-delivered';
      case 'cancelled': return 'status-cancelled';
      default: return 'status-default';
    }
  }

  getInitial(name: string): string {
    return name ? name.charAt(0).toUpperCase() : '?';
  }
}
