using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using QuickEats.API.Data;
using QuickEats.API.DTOs;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;

namespace QuickEats.API.Repositories
{
    public class DashboardRepository : IDashboardRepository
    {
        public static readonly Expression<Func<Order, bool>> RevenueOrderFilter =
            order =>
                order.Status != "Cancelled" &&
                (order.PaymentMethod == "Cash On Delivery" ||
                 order.Payments.Any(p => p.PaymentStatus == "Success"));

        private readonly AppDbContext _context;

        public DashboardRepository(
            AppDbContext context
        )
        {
            _context = context;
        }

        public async Task<DashboardDto> GetDashboardAsync()
        {

            return new DashboardDto
            {

                // Count Restaurants.
                TotalRestaurants =
                await _context.Restaurants.CountAsync(),

                // Count Menus.
                TotalMenus =
                await _context.MenuItems.CountAsync(),

                // Count Orders.
                TotalOrders =
                await _context.Orders.CountAsync(),

                // Count Users.
                TotalUsers =
                await _context.Users.CountAsync(),

                // Calculate Revenue (excluding cancelled orders and unconfirmed online payments).
                TotalRevenue =
                await _context.Orders
                .Where(RevenueOrderFilter)
                .SumAsync(order => order.TotalAmount)

            };

        }

        public async Task<DashboardDto> GetOwnerDashboardAsync(int ownerId)
        {
            var ownerRestaurantIds = await _context.Restaurants
                .Where(r => r.OwnerId == ownerId)
                .Select(r => r.Id)
                .ToListAsync();

            return new DashboardDto
            {
                TotalRestaurants = ownerRestaurantIds.Count,

                TotalMenus = await _context.MenuItems
                    .CountAsync(m => ownerRestaurantIds.Contains(m.RestaurantId)),

                TotalOrders = await _context.Orders
                    .CountAsync(o => ownerRestaurantIds.Contains(o.RestaurantId)),

                TotalUsers = await _context.Orders
                    .Where(o => ownerRestaurantIds.Contains(o.RestaurantId))
                    .Select(o => o.UserId)
                    .Distinct()
                    .CountAsync(),

                TotalRevenue = await _context.Orders
                    .Where(o => ownerRestaurantIds.Contains(o.RestaurantId))
                    .Where(RevenueOrderFilter)
                    .SumAsync(o => o.TotalAmount)
            };
        }

        public async Task<AdminDashboardOverviewDto> GetAdminOverviewAsync()
        {
            var totalRestaurants = await _context.Restaurants.CountAsync();
            var totalMenus = await _context.MenuItems.CountAsync();

            var roleCounts = await _context.Users
                .AsNoTracking()
                .GroupBy(u => u.Role)
                .Select(g => new { Role = g.Key, Count = g.Count() })
                .ToListAsync();

            var totalUsers = roleCounts.Sum(r => r.Count);
            var totalCustomers = roleCounts
                .Where(r => string.IsNullOrWhiteSpace(r.Role) || string.Equals(r.Role, "Customer", StringComparison.OrdinalIgnoreCase))
                .Sum(r => r.Count);
            var totalOwners = roleCounts
                .Where(r => string.Equals(r.Role, "Owner", StringComparison.OrdinalIgnoreCase))
                .Sum(r => r.Count);
            var totalDeliveryPartners = roleCounts
                .Where(r => r.Role != null && (r.Role.Contains("Delivery", StringComparison.OrdinalIgnoreCase) || r.Role.Contains("Rider", StringComparison.OrdinalIgnoreCase)))
                .Sum(r => r.Count);

            var statusCounts = await _context.Orders
                .AsNoTracking()
                .GroupBy(o => o.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();

            var totalOrders = statusCounts.Sum(s => s.Count);
            var totalRevenue = await _context.Orders
                .AsNoTracking()
                .Where(RevenueOrderFilter)
                .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;

            var breakdown = new OrderStatusBreakdownDto();
            foreach (var entry in statusCounts)
            {
                var status = (entry.Status ?? string.Empty).Trim().ToLowerInvariant();
                if (status == "pending" || status == "placed") breakdown.Pending += entry.Count;
                else if (status == "confirmed") breakdown.Confirmed += entry.Count;
                else if (status == "preparing") breakdown.Preparing += entry.Count;
                else if (status.Contains("ready")) breakdown.Ready += entry.Count;
                else if (status.Contains("out") || status.Contains("delivery")) breakdown.OutForDelivery += entry.Count;
                else if (status == "delivered" || status == "completed") breakdown.Delivered += entry.Count;
                else if (status == "cancelled") breakdown.Cancelled += entry.Count;
            }

            var recentOrders = await _context.Orders
                .AsNoTracking()
                .OrderByDescending(o => o.CreatedAt)
                .Take(6)
                .Select(o => new RecentAdminOrderDto
                {
                    Id = o.Id,
                    UserId = o.UserId,
                    CustomerName = o.User != null ? o.User.Name : $"Customer #{o.UserId}",
                    RestaurantId = o.RestaurantId,
                    RestaurantName = o.Restaurant != null ? o.Restaurant.Name : $"Restaurant #{o.RestaurantId}",
                    TotalAmount = o.TotalAmount,
                    Status = o.Status,
                    CreatedAt = o.CreatedAt
                })
                .ToListAsync();

            var restaurantOrderStats = await _context.Orders
                .AsNoTracking()
                .Where(o => o.Status != "Cancelled")
                .GroupBy(o => o.RestaurantId)
                .Select(g => new
                {
                    RestaurantId = g.Key,
                    OrderCount = g.Count(),
                    Revenue = g.Sum(o =>
                        (o.PaymentMethod == "Cash On Delivery" || o.Payments.Any(p => p.PaymentStatus == "Success"))
                            ? o.TotalAmount
                            : 0m)
                })
                .OrderByDescending(x => x.OrderCount)
                .ThenByDescending(x => x.Revenue)
                .Take(5)
                .ToListAsync();

            var topRestaurantIds = restaurantOrderStats.Select(x => x.RestaurantId).ToList();
            var restaurantsInfo = await _context.Restaurants
                .AsNoTracking()
                .Where(r => topRestaurantIds.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id);

            var ratingsMap = await _context.Reviews
                .AsNoTracking()
                .Where(r => topRestaurantIds.Contains(r.RestaurantId))
                .GroupBy(r => r.RestaurantId)
                .Select(g => new { RestaurantId = g.Key, Avg = g.Average(r => (double)r.Rating) })
                .ToDictionaryAsync(x => x.RestaurantId, x => x.Avg);

            var topRestaurants = restaurantOrderStats
                .Select(s =>
                {
                    restaurantsInfo.TryGetValue(s.RestaurantId, out var r);
                    ratingsMap.TryGetValue(s.RestaurantId, out var avg);
                    return new TopAdminRestaurantDto
                    {
                        Id = s.RestaurantId,
                        Name = r?.Name ?? $"Restaurant #{s.RestaurantId}",
                        OrderCount = s.OrderCount,
                        Revenue = s.Revenue,
                        Rating = avg > 0 ? Math.Round(avg, 1) : 4.5,
                        ImageUrl = r?.ImageUrl ?? string.Empty
                    };
                })
                .ToList();

            var topDishes = await _context.OrderItems
                .AsNoTracking()
                .Where(oi => oi.Order.Status != "Cancelled")
                .GroupBy(oi => new
                {
                    Name = oi.MenuItem != null ? oi.MenuItem.Name : $"Item #{oi.MenuItemId}",
                    RestaurantName = oi.Order.Restaurant != null ? oi.Order.Restaurant.Name : string.Empty
                })
                .Select(g => new TopAdminDishDto
                {
                    Name = g.Key.Name,
                    RestaurantName = g.Key.RestaurantName,
                    OrderCount = g.Sum(oi => oi.Quantity),
                    Revenue = g.Sum(oi =>
                        (oi.Order.PaymentMethod == "Cash On Delivery" || oi.Order.Payments.Any(p => p.PaymentStatus == "Success"))
                            ? (oi.TotalPrice > 0 ? oi.TotalPrice : oi.UnitPrice * oi.Quantity)
                            : 0m)
                })
                .OrderByDescending(d => d.OrderCount)
                .Take(5)
                .ToListAsync();

            return new AdminDashboardOverviewDto
            {
                TotalRestaurants = totalRestaurants,
                TotalMenus = totalMenus,
                TotalOrders = totalOrders,
                TotalUsers = totalUsers,
                TotalRevenue = totalRevenue,
                TotalCustomers = totalCustomers,
                TotalOwners = totalOwners,
                TotalDeliveryPartners = totalDeliveryPartners,
                StatusBreakdown = breakdown,
                RecentOrders = recentOrders,
                TopRestaurants = topRestaurants,
                TopDishes = topDishes
            };
        }

    }
}