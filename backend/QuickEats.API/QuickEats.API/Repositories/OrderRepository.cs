using Microsoft.EntityFrameworkCore;
using QuickEats.API.Common;
using QuickEats.API.Data;
using QuickEats.API.DTos.Order;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using System.Threading.Tasks;

namespace QuickEats.API.Repositories
{
    public class OrderRepository : IOrderRepository
    {
        private readonly AppDbContext _context;
        public OrderRepository(AppDbContext context)
        {
            _context = context;
        }


        public async Task<IEnumerable<Order>> GetAllAsync()
        {
            return await _context.Orders
                .AsNoTracking()
                .Include(o => o.User)
                .Include(o => o.Restaurant)
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.MenuItem)
                .Include(o => o.Payments)
                .Include(o => o.OrderDeliveries)
                .ThenInclude(od => od.DeliveryPartner)
                .ToListAsync();

        }

        public async Task<PagedResult<Order>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, string? status = null)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = _context.Orders
                .AsNoTracking()
                .Include(o => o.User)
                .Include(o => o.Restaurant)
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.MenuItem)
                .Include(o => o.Payments)
                .Include(o => o.OrderDeliveries)
                .ThenInclude(od => od.DeliveryPartner)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status.Trim(), "all", StringComparison.OrdinalIgnoreCase))
            {
                var normalizedStatus = status.Replace(" ", "").ToLower();
                query = query.Where(o => o.Status.Replace(" ", "").ToLower() == normalizedStatus);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var rawTerm = search.Trim();
                var term = rawTerm.ToLower();
                var hasNumericId = int.TryParse(rawTerm.TrimStart('#'), out var orderIdTerm);

                query = query.Where(o =>
                    (hasNumericId && o.Id == orderIdTerm) ||
                    o.Id.ToString().Contains(term) ||
                    (o.User != null && o.User.Name.ToLower().Contains(term)) ||
                    (o.Restaurant != null && o.Restaurant.Name.ToLower().Contains(term)) ||
                    (o.PhoneNumber != null && o.PhoneNumber.ToLower().Contains(term)) ||
                    (o.DeliveryAddress != null && o.DeliveryAddress.ToLower().Contains(term)) ||
                    o.OrderDeliveries.Any(od => od.DeliveryPartner != null && od.DeliveryPartner.Name.ToLower().Contains(term)));
            }

            query = sortBy?.ToLower() switch
            {
                "id" => sortDesc ? query.OrderByDescending(o => o.Id) : query.OrderBy(o => o.Id),
                "totalamount" => sortDesc ? query.OrderByDescending(o => o.TotalAmount) : query.OrderBy(o => o.TotalAmount),
                "status" => sortDesc ? query.OrderByDescending(o => o.Status) : query.OrderBy(o => o.Status),
                "createdat" => sortDesc ? query.OrderByDescending(o => o.CreatedAt) : query.OrderBy(o => o.CreatedAt),
                "restaurantname" => sortDesc ? query.OrderByDescending(o => o.Restaurant!.Name) : query.OrderBy(o => o.Restaurant!.Name),
                "customername" => sortDesc ? query.OrderByDescending(o => o.User!.Name) : query.OrderBy(o => o.User!.Name),
                _ => query.OrderByDescending(o => o.CreatedAt)
            };

            var totalCount = await query.CountAsync();
            var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            return new PagedResult<Order>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<OrderSummaryDto> GetSummaryAsync()
        {
            var grouped = await _context.Orders
                .AsNoTracking()
                .GroupBy(o => o.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync();

            var inProgressStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "pending",
                "confirmed",
                "preparing",
                "ready for pickup",
                "ready",
                "assigned",
                "picked up",
                "out for delivery",
                "outfordelivery"
            };

            var total = grouped.Sum(g => g.Count);
            var pending = grouped.Where(g => inProgressStatuses.Contains((g.Status ?? string.Empty).Trim())).Sum(g => g.Count);
            var delivered = grouped.Where(g => string.Equals((g.Status ?? string.Empty).Trim(), "delivered", StringComparison.OrdinalIgnoreCase)).Sum(g => g.Count);
            var revenue = await _context.Orders
                .AsNoTracking()
                .Where(DashboardRepository.RevenueOrderFilter)
                .SumAsync(o => (decimal?)o.TotalAmount) ?? 0m;

            return new OrderSummaryDto
            {
                Total = total,
                Pending = pending,
                Delivered = delivered,
                Revenue = revenue
            };
        }


        public async Task<Order?> GetByIdAsync(int id)
        {
            return await _context.Orders
                .Include(o => o.User)
                .Include(o => o.Restaurant)
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.MenuItem)
                .Include(o => o.Payments)
                .Include(o => o.OrderDeliveries)
                .ThenInclude(od => od.DeliveryPartner)
                .FirstOrDefaultAsync(o => o.Id == id);
        }

      public async Task<List<Order>> GetByUserIdAsync(int userId)
{
    return await _context.Orders
        .AsNoTracking()
        .Where(o => o.UserId == userId)
        .Include(o => o.User)
        .Include(o => o.Restaurant)
        .Include(o => o.OrderItems)
        .ThenInclude(oi => oi.MenuItem)
        .Include(o => o.Payments)
        .Include(o => o.OrderDeliveries)
        .ThenInclude(od => od.DeliveryPartner)
        .ToListAsync();
}

      // Orders for all restaurants owned by one Owner.
      public async Task<List<Order>> GetByOwnerIdAsync(int ownerId)
{
    return await _context.Orders
        .AsNoTracking()
        .Where(o => o.Restaurant.OwnerId == ownerId)
        .Include(o => o.User)
        .Include(o => o.Restaurant)
        .Include(o => o.OrderItems)
        .ThenInclude(oi => oi.MenuItem)
        .Include(o => o.Payments)
        .Include(o => o.OrderDeliveries)
        .ThenInclude(od => od.DeliveryPartner)
        .ToListAsync();
}


        public async Task AddAsync(Order order)
        {
            await _context.Orders.AddAsync(order);
        }


        public void Update(Order order)
        {
            _context.Orders.Update(order);
        }

        public void Delete(Order order)
        {
            _context.Orders.Remove(order);
        }

        public async Task AddAdminOverrideAsync(AdminOrderOverride adminOrderOverride)
        {
            await _context.AdminOrderOverrides.AddAsync(adminOrderOverride);
        }

        public Task SaveChangesAsync()
        {
            return _context.SaveChangesAsync();
        }
    }
}