import { Component, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { AdminNavComponent } from '../../../shared/admin-nav/admin-nav';
import { DashboardService } from '../../../core/services/dashboard.service';
import { AdminDashboardOverview, DashboardModel } from '../../../core/models/dashboard.model';
import { OrderModel } from '../../../core/models/order.model';
import { Restaurant } from '../../../core/models/restaurant.model';
import { UserModel } from '../../../core/models/user.model';
import { MenuItem } from '../../../core/models/menu.model';
import { resolveImageUrl } from '../../../core/utils/image-url.util';

interface TopRestaurant {
  id: number;
  name: string;
  orderCount: number;
  revenue: number;
  rating: number;
  imageUrl: string;
}

interface TopDish {
  name: string;
  orderCount: number;
  revenue: number;
  restaurantName: string;
}

@Component({
  selector: 'app-admin-dashboard',
  standalone: true,
  imports: [CommonModule, RouterLink, AdminNavComponent],
  templateUrl: './admin-dashboard.html',
  styleUrl: './admin-dashboard.scss'
})
export class AdminDashboard implements OnInit, OnDestroy {
  dashboard = signal<DashboardModel | null>(null);
  overview = signal<AdminDashboardOverview | null>(null);
  orders = signal<OrderModel[]>([]);
  restaurants = signal<Restaurant[]>([]);
  users = signal<UserModel[]>([]);
  menus = signal<MenuItem[]>([]);
  isLoading = signal(true);
  loadError = signal('');

  totalOrdersCount = computed(() => this.overview()?.totalOrders ?? this.orders().length);
  totalRestaurantsCount = computed(() => this.overview()?.totalRestaurants ?? this.restaurants().length);
  totalMenusCount = computed(() => this.overview()?.totalMenus ?? this.menus().length);

  // Derived summaries (aggregate overview first, signal fallback for tests)
  totalCustomers = computed(() => {
    const ov = this.overview();
    if (ov) return ov.totalCustomers;
    return this.users().filter(u => !u.role || u.role.toLowerCase() === 'customer').length;
  });

  totalOwners = computed(() => {
    const ov = this.overview();
    if (ov) return ov.totalOwners;
    return this.users().filter(u => u.role?.toLowerCase() === 'owner').length;
  });

  totalDeliveryPartners = computed(() => {
    const ov = this.overview();
    if (ov) return ov.totalDeliveryPartners;
    return this.users().filter(u => u.role?.toLowerCase().includes('delivery') || u.role?.toLowerCase().includes('rider')).length;
  });

  private countsTowardRevenue(order: OrderModel): boolean {
    return order.status?.toLowerCase() !== 'cancelled' &&
      (order.paymentMethod === 'Cash On Delivery' || order.paymentStatus === 'Success');
  }

  totalRevenue = computed(() => {
    const ov = this.overview();
    if (ov) return ov.totalRevenue;
    return this.orders()
      .filter(o => this.countsTowardRevenue(o))
      .reduce((sum, o) => sum + (o.totalAmount || 0), 0);
  });

  statusBreakdown = computed(() => {
    const ov = this.overview();
    if (ov) return ov.statusBreakdown;
    const list = this.orders();
    return {
      pending: list.filter(o => o.status?.toLowerCase() === 'pending').length,
      confirmed: list.filter(o => o.status?.toLowerCase() === 'confirmed').length,
      preparing: list.filter(o => o.status?.toLowerCase() === 'preparing').length,
      ready: list.filter(o => o.status?.toLowerCase().includes('ready')).length,
      outForDelivery: list.filter(o => o.status?.toLowerCase().includes('out') || o.status?.toLowerCase().includes('delivery')).length,
      delivered: list.filter(o => o.status?.toLowerCase() === 'delivered').length,
      cancelled: list.filter(o => o.status?.toLowerCase() === 'cancelled').length,
    };
  });

  recentOrders = computed(() => {
    const ov = this.overview();
    if (ov) return ov.recentOrders;
    return this.orders().slice(0, 6);
  });

  topRestaurants = computed(() => {
    const ov = this.overview();
    if (ov) {
      return ov.topRestaurants.map(r => ({
        id: r.id,
        name: r.name,
        orderCount: r.orderCount,
        revenue: r.revenue,
        rating: r.rating || 4.5,
        imageUrl: resolveImageUrl(r.imageUrl) || '/assets/images/restaurant-placeholder.jpg'
      }));
    }

    const ordersList = this.orders();
    const restMap = new Map<number, { count: number; revenue: number }>();

    ordersList.forEach(o => {
      if (o.status?.toLowerCase() !== 'cancelled') {
        const cur = restMap.get(o.restaurantId) || { count: 0, revenue: 0 };
        cur.count++;
        if (this.countsTowardRevenue(o)) {
          cur.revenue += o.totalAmount || 0;
        }
        restMap.set(o.restaurantId, cur);
      }
    });

    const list: TopRestaurant[] = [];
    this.restaurants().forEach(r => {
      const stats = restMap.get(r.id) || { count: 0, revenue: 0 };
      list.push({
        id: r.id,
        name: r.name,
        orderCount: stats.count,
        revenue: stats.revenue,
        rating: r.rating || 4.5,
        imageUrl: resolveImageUrl(r.imageUrl) || '/assets/images/restaurant-placeholder.jpg'
      });
    });

    return list.sort((a, b) => b.orderCount - a.orderCount || b.revenue - a.revenue).slice(0, 5);
  });

  topDishes = computed(() => {
    const ov = this.overview();
    if (ov) return ov.topDishes;

    const itemMap = new Map<string, { count: number; revenue: number; restName: string }>();

    this.orders().forEach(o => {
      if (o.status?.toLowerCase() !== 'cancelled' && o.items) {
        const includeRevenue = this.countsTowardRevenue(o);
        o.items.forEach(item => {
          const name = item.name || `Item #${item.menuItemId}`;
          const cur = itemMap.get(name) || { count: 0, revenue: 0, restName: o.restaurantName || '' };
          cur.count += item.quantity || 1;
          if (includeRevenue) {
            cur.revenue += (item.totalPrice || item.unitPrice * item.quantity || 0);
          }
          itemMap.set(name, cur);
        });
      }
    });

    const list: TopDish[] = [];
    itemMap.forEach((val, name) => {
      list.push({
        name,
        orderCount: val.count,
        revenue: val.revenue,
        restaurantName: val.restName
      });
    });

    return list.sort((a, b) => b.orderCount - a.orderCount).slice(0, 5);
  });

  private loadSub?: Subscription;

  constructor(
    private dashboardService: DashboardService
  ) {}

  ngOnInit(): void {
    this.loadDashboardData();
  }

  ngOnDestroy(): void {
    this.loadSub?.unsubscribe();
  }

  loadDashboardData(): void {
    this.loadSub?.unsubscribe();
    this.isLoading.set(true);
    this.loadError.set('');

    this.loadSub = this.dashboardService.getAdminOverview().subscribe({
      next: (ov) => {
        this.overview.set(ov);
        this.dashboard.set({
          totalRestaurants: ov.totalRestaurants,
          totalMenus: ov.totalMenus,
          totalOrders: ov.totalOrders,
          totalUsers: ov.totalUsers,
          totalRevenue: ov.totalRevenue
        });
        this.isLoading.set(false);
      },
      error: () => {
        this.isLoading.set(false);
        this.loadError.set('Could not load dashboard overview from server.');
      }
    });
  }

  getStatusClass(status: string): string {
    switch (status?.toLowerCase()) {
      case 'delivered':
      case 'completed':
        return 'status-badge--success';
      case 'pending':
      case 'placed':
        return 'status-badge--warning';
      case 'preparing':
      case 'confirmed':
        return 'status-badge--info';
      case 'ready for pickup':
      case 'ready':
      case 'out for delivery':
      case 'outfordelivery':
        return 'status-badge--purple';
      case 'cancelled':
        return 'status-badge--danger';
      default:
        return 'status-badge--default';
    }
  }
}
