import { Routes } from '@angular/router';
import { Home } from './features/customer/home/home';
import { CustomerLayout } from './layout/customer-layout/customer-layout';
import { DeliveryLayout } from './layout/delivery-layout/delivery-layout';
import { authGuard } from './guards/auth.guard';
import { adminGuard } from './guards/admin.guard';
import { ownerGuard } from './guards/owner.guard';
import { deliveryPartnerGuard } from './guards/delivery-partner.guard';
import { customerGuard } from './guards/customer.guard';

export const routes: Routes = [

  // ==========================================
  // AUTH (No Navbar/Footer)
  // ==========================================
  {
    path: 'register',
    loadComponent: () =>
      import('./features/auth/register/register')
        .then(m => m.RegisterComponent)
  },
  {
    path: 'login',
    loadComponent: () =>
      import('./features/auth/login/login')
        .then(m => m.LoginComponent)
  },

  // ==========================================
  // CUSTOMER PAGES (With Navbar + Footer)
  // ==========================================
  {
    path: '',
    component: CustomerLayout,
    children: [
      {
        path: '',
        component: Home
      },
      {
        path: 'restaurants',
        loadComponent: () =>
          import('./features/customer/restaurants/restaurants')
            .then(m => m.RestaurantsComponent)
      },
      {
        path: 'restaurant/:id',
        loadComponent: () =>
          import('./features/customer/restaurant-details/restaurant-details')
            .then(m => m.RestaurantDetailsComponent)
      },
      {
        path: 'restaurants/:id',
        loadComponent: () =>
          import('./features/customer/restaurant-details/restaurant-details')
            .then(m => m.RestaurantDetailsComponent)
      },
      {
        path: 'offers',
        loadComponent: () =>
          import('./features/customer/offers/offers')
            .then(m => m.OffersComponent)
      },
      {
        path: 'cart',
        loadComponent: () =>
          import('./features/customer/cart/cart')
            .then(m => m.CartComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'checkout',
        loadComponent: () =>
          import('./features/customer/checkout/checkout')
            .then(m => m.CheckoutComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'orders',
        loadComponent: () =>
          import('./features/customer/order-history/order-history')
            .then(m => m.OrderHistoryComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'orders/:id',
        loadComponent: () =>
          import('./features/customer/order-details/order-details')
            .then(m => m.OrderDetailsComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'orders/:id/track',
        loadComponent: () =>
          import('./features/customer/order-tracking/order-tracking')
            .then(m => m.OrderTrackingComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'payment',
        loadComponent: () =>
          import('./features/customer/payment/payment')
            .then(m => m.PaymentComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'payments',
        loadComponent: () =>
          import('./features/customer/payment-history/payment-history')
            .then(m => m.PaymentHistoryComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'order-tracking/:orderId',
        loadComponent: () =>
          import('./features/customer/delivery-tracking/delivery-tracking')
            .then(m => m.DeliveryTrackingComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./features/customer/customer-dashboard/customer-dashboard')
            .then(m => m.CustomerDashboardComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'profile',
        loadComponent: () =>
          import('./features/customer/profile/profile')
            .then(m => m.ProfileComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'wishlist',
        loadComponent: () =>
          import('./features/customer/wishlist/wishlist')
            .then(m => m.WishlistComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'favorites',
        loadComponent: () =>
          import('./features/customer/favorites/favorites')
            .then(m => m.FavoritesComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'coupons',
        loadComponent: () =>
          import('./features/customer/coupons/coupons')
            .then(m => m.CouponsComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'notifications',
        loadComponent: () =>
          import('./features/customer/notifications/notifications')
            .then(m => m.NotificationsComponent),
        canActivate: [authGuard]
      },
      {
        path: 'saved-address',
        loadComponent: () =>
          import('./features/customer/saved-address/saved-address')
            .then(m => m.SavedAddressComponent),
        canActivate: [customerGuard]
      },
      {
        path: 'reviews',
        loadComponent: () =>
          import('./features/customer/reviews/reviews')
            .then(m => m.ReviewsComponent),
        canActivate: [authGuard]
      },
      {
        path: 'help',
        loadComponent: () =>
          import('./features/customer/support/help')
            .then(m => m.HelpComponent)
      },
      {
        path: 'about',
        loadComponent: () =>
          import('./features/customer/support/static-pages')
            .then(m => m.AboutComponent)
      },
      {
        path: 'contact',
        loadComponent: () =>
          import('./features/customer/support/static-pages')
            .then(m => m.ContactComponent)
      },
      {
        path: 'terms',
        loadComponent: () =>
          import('./features/customer/support/static-pages')
            .then(m => m.TermsComponent)
      },
      {
        path: 'privacy',
        loadComponent: () =>
          import('./features/customer/support/static-pages')
            .then(m => m.PrivacyComponent)
      },
      {
        path: 'refund-policy',
        loadComponent: () =>
          import('./features/customer/support/static-pages')
            .then(m => m.RefundPolicyComponent)
      }
    ]
  },

  // ==========================================
  // ADMIN PAGES
  // ==========================================
  {
    path: 'admin/dashboard',
    loadComponent: () =>
      import('./features/admin/admin-dashboard/admin-dashboard')
        .then(m => m.AdminDashboard),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/users',
    loadComponent: () =>
      import('./features/admin/admin-users/admin-users')
        .then(m => m.AdminUsers),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/owners',
    loadComponent: () =>
      import('./features/admin/admin-owners/admin-owners')
        .then(m => m.AdminOwners),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/categories',
    loadComponent: () =>
      import('./features/admin/admin-categories/admin-categories')
        .then(m => m.AdminCategories),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/coupons',
    loadComponent: () =>
      import('./features/admin/admin-coupons/admin-coupons')
        .then(m => m.AdminCoupons),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/restaurants',
    loadComponent: () =>
      import('./features/admin/admin-restaurants/admin-restaurants')
        .then(m => m.AdminRestaurants),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/add-restaurant',
    loadComponent: () =>
      import('./features/admin/admin-add-restaurant/admin-add-restaurant')
        .then(m => m.AdminAddRestaurant),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/edit-restaurant/:id',
    loadComponent: () =>
      import('./features/admin/admin-edit-restaurant/admin-edit-restaurant')
        .then(m => m.AdminEditRestaurant),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/menu',
    loadComponent: () =>
      import('./features/admin/admin-menu/admin-menu')
        .then(m => m.AdminMenu),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/add-menu',
    loadComponent: () =>
      import('./features/admin/admin-add-menu/admin-add-menu')
        .then(m => m.AdminAddMenu),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/edit-menu/:id',
    loadComponent: () =>
      import('./features/admin/admin-edit-menu/admin-edit-menu')
        .then(m => m.AdminEditMenu),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/order',
    loadComponent: () =>
      import('./features/admin/admin-order/admin-order')
        .then(m => m.AdminOrders),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/orders',
    loadComponent: () =>
      import('./features/admin/admin-order/admin-order')
        .then(m => m.AdminOrders),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/order-details/:id',
    loadComponent: () =>
      import('./features/admin/admin-order-details/admin-order-details')
        .then(m => m.AdminOrderDetails),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/payment-details/:id',
    loadComponent: () =>
      import('./features/admin/admin-payment-details/admin-payment-details')
        .then(m => m.AdminPaymentDetails),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/payment',
    loadComponent: () =>
      import('./features/admin/admin-payment/admin-payment')
        .then(m => m.AdminPayment),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/payments',
    loadComponent: () =>
      import('./features/admin/admin-payment/admin-payment')
        .then(m => m.AdminPayment),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/delivery',
    loadComponent: () =>
      import('./features/admin/admin-delivery/admin-delivery')
        .then(m => m.AdminDelivery),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/deliveries',
    loadComponent: () =>
      import('./features/admin/admin-delivery/admin-delivery')
        .then(m => m.AdminDelivery),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/delivery-partners',
    loadComponent: () =>
      import('./features/admin/admin-delivery-partners/admin-delivery-partners')
        .then(m => m.AdminDeliveryPartners),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/riders',
    loadComponent: () =>
      import('./features/admin/admin-delivery-partners/admin-delivery-partners')
        .then(m => m.AdminDeliveryPartners),
    canActivate: [adminGuard]
  },
  {
    path: 'admin/reviews',
    loadComponent: () =>
      import('./features/admin/admin-reviews/admin-reviews')
        .then(m => m.AdminReviews),
    canActivate: [adminGuard]
  },

  // ==========================================
  // OWNER PAGES
  // ==========================================
  {
    path: 'owner',
    loadComponent: () =>
      import('./features/owner/owner-dashboard/owner-dashboard')
        .then(m => m.OwnerDashboardComponent),
    canActivate: [ownerGuard]
  },
  {
    path: 'owner/restaurants',
    loadComponent: () =>
      import('./features/owner/owner-restaurants/owner-restaurants')
        .then(m => m.OwnerRestaurantsComponent),
    canActivate: [ownerGuard]
  },
  {
    path: 'owner/restaurants/new',
    loadComponent: () =>
      import('./features/owner/owner-restaurant-form/owner-restaurant-form')
        .then(m => m.OwnerRestaurantFormComponent),
    canActivate: [ownerGuard]
  },
  {
    path: 'owner/restaurants/:id/edit',
    loadComponent: () =>
      import('./features/owner/owner-restaurant-form/owner-restaurant-form')
        .then(m => m.OwnerRestaurantFormComponent),
    canActivate: [ownerGuard]
  },
  {
    path: 'owner/menu/:id',
    loadComponent: () =>
      import('./features/owner/owner-menu/owner-menu')
        .then(m => m.OwnerMenuComponent),
    canActivate: [ownerGuard]
  },
  {
    path: 'owner/menu/:restaurantId/new',
    loadComponent: () =>
      import('./features/owner/owner-menu-item-form/owner-menu-item-form')
        .then(m => m.OwnerMenuItemFormComponent),
    canActivate: [ownerGuard]
  },
  {
    path: 'owner/menu/:restaurantId/:itemId/edit',
    loadComponent: () =>
      import('./features/owner/owner-menu-item-form/owner-menu-item-form')
        .then(m => m.OwnerMenuItemFormComponent),
    canActivate: [ownerGuard]
  },
  {
    path: 'owner/orders',
    loadComponent: () =>
      import('./features/owner/owner-orders/owner-orders')
        .then(m => m.OwnerOrdersComponent),
    canActivate: [ownerGuard]
  },
  {
    path: 'owner/reviews',
    loadComponent: () =>
      import('./features/owner/owner-reviews/owner-reviews')
        .then(m => m.OwnerReviewsComponent),
    canActivate: [ownerGuard]
  },
  {
    path: 'owner/profile',
    loadComponent: () =>
      import('./features/owner/owner-profile/owner-profile')
        .then(m => m.OwnerProfileComponent),
    canActivate: [ownerGuard]
  },

  // ==========================================
  // DELIVERY PARTNER (Dedicated Operations Layout)
  // ==========================================
  {
    path: 'delivery',
    component: DeliveryLayout,
    canActivate: [deliveryPartnerGuard],
    children: [
      {
        path: '',
        redirectTo: 'dashboard',
        pathMatch: 'full'
      },
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./features/delivery-partner/rider-dashboard/rider-dashboard')
            .then(m => m.RiderDashboardComponent)
      },
      {
        path: 'deliveries',
        loadComponent: () =>
          import('./features/delivery-partner/rider-deliveries/rider-deliveries')
            .then(m => m.RiderDeliveriesComponent)
      },
      {
        path: 'deliveries/:id',
        loadComponent: () =>
          import('./features/delivery-partner/rider-delivery-details/rider-delivery-details')
            .then(m => m.RiderDeliveryDetailsComponent)
      },
      {
        path: 'history',
        loadComponent: () =>
          import('./features/delivery-partner/rider-history/rider-history')
            .then(m => m.RiderHistoryComponent)
      },
      {
        path: 'profile',
        loadComponent: () =>
          import('./features/delivery-partner/rider-profile/rider-profile')
            .then(m => m.RiderProfileComponent)
      }
    ]
  },
  {
    path: 'delivery-partner',
    redirectTo: 'delivery/dashboard',
    pathMatch: 'full'
  },
  {
    path: 'rider',
    redirectTo: 'delivery/dashboard',
    pathMatch: 'full'
  },
  {
    path: '**',
    redirectTo: ''
  }
];
