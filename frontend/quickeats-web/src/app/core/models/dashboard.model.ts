// Dashboard Data Structure.
// One object stores Dashboard data.

export interface DashboardModel{

// Total Restaurants.
totalRestaurants:number;

// Total Menu Items.
totalMenus:number;

// Total Orders.
totalOrders:number;

// Total Users.
totalUsers:number;

// Total Revenue.
totalRevenue:number;

}

export interface OrderStatusBreakdown {
  pending: number;
  confirmed: number;
  preparing: number;
  ready: number;
  outForDelivery: number;
  delivered: number;
  cancelled: number;
}

export interface RecentAdminOrder {
  id: number;
  userId: number;
  customerName: string;
  restaurantId: number;
  restaurantName: string;
  totalAmount: number;
  status: string;
  createdAt: Date | string;
}

export interface TopAdminRestaurant {
  id: number;
  name: string;
  orderCount: number;
  revenue: number;
  rating: number;
  imageUrl: string;
}

export interface TopAdminDish {
  name: string;
  orderCount: number;
  revenue: number;
  restaurantName: string;
}

export interface AdminDashboardOverview extends DashboardModel {
  totalCustomers: number;
  totalOwners: number;
  totalDeliveryPartners: number;
  statusBreakdown: OrderStatusBreakdown;
  recentOrders: RecentAdminOrder[];
  topRestaurants: TopAdminRestaurant[];
  topDishes: TopAdminDish[];
}
