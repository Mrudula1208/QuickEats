using Microsoft.EntityFrameworkCore;
using QuickEats.API.Common;
using QuickEats.API.Data;
using QuickEats.API.DTos.OrderDelivery;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;

namespace QuickEats.API.Repositories
{
    public class OrderDeliveryRepository:IOrderDeliveryRepository
    {
        private readonly AppDbContext _context;
        public OrderDeliveryRepository(AppDbContext context)
        {

            _context = context;

        }

        // Always load the full Order along with its details and DeliveryPartner.
        private IQueryable<OrderDelivery> QueryWithOrder()
        {
            return _context.OrderDeliveries
                .Include(d => d.DeliveryPartner)
                .Include(d => d.Order!)
                    .ThenInclude(o => o.User)
                .Include(d => d.Order!)
                    .ThenInclude(o => o.Restaurant)
                .Include(d => d.Order!)
                    .ThenInclude(o => o.Payments)
                .Include(d => d.Order!)
                    .ThenInclude(o => o.OrderItems)
                        .ThenInclude(oi => oi.MenuItem);
        }

        public async Task <IEnumerable<OrderDelivery>> GetAllAsync()
        {
            return await QueryWithOrder()
                .AsNoTracking()
                .ToListAsync();

        }

        public async Task<PagedResult<OrderDelivery>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, string? status = null)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = QueryWithOrder().AsNoTracking();

            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status.Trim(), "all", StringComparison.OrdinalIgnoreCase))
            {
                var normalizedStatus = status.Replace(" ", "").ToLower();
                query = query.Where(d => d.DeliveryStatus.Replace(" ", "").ToLower() == normalizedStatus);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(d =>
                    d.Id.ToString().Contains(term) ||
                    d.OrderId.ToString().Contains(term) ||
                    (d.DeliveryPartner != null && d.DeliveryPartner.Name.ToLower().Contains(term)) ||
                    (d.Order != null && d.Order.User != null && d.Order.User.Name.ToLower().Contains(term)) ||
                    (d.Order != null && d.Order.Restaurant != null && d.Order.Restaurant.Name.ToLower().Contains(term)) ||
                    (d.Order != null && d.Order.DeliveryAddress != null && d.Order.DeliveryAddress.ToLower().Contains(term)));
            }

            query = sortBy?.ToLower() switch
            {
                "status" => sortDesc ? query.OrderByDescending(d => d.DeliveryStatus) : query.OrderBy(d => d.DeliveryStatus),
                "orderid" => sortDesc ? query.OrderByDescending(d => d.OrderId) : query.OrderBy(d => d.OrderId),
                "assignedat" => sortDesc ? query.OrderByDescending(d => d.AssignedAt) : query.OrderBy(d => d.AssignedAt),
                _ => query.OrderByDescending(d => d.AssignedAt)
            };

            var totalCount = await query.CountAsync();
            var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            return new PagedResult<OrderDelivery>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<OrderDeliverySummaryDto> GetSummaryAsync()
        {
            var grouped = await _context.OrderDeliveries
                .AsNoTracking()
                .GroupBy(d => new
                {
                    Status = d.DeliveryStatus,
                    IsOrderCancelled = d.Order != null && d.Order.Status == "Cancelled"
                })
                .Select(g => new
                {
                    g.Key.Status,
                    g.Key.IsOrderCancelled,
                    Count = g.Count()
                })
                .ToListAsync();

            var activeStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "assigned",
                "picked up",
                "pickedup",
                "out for delivery",
                "outfordelivery"
            };

            var total = grouped.Sum(g => g.Count);
            var active = grouped
                .Where(g => !g.IsOrderCancelled && activeStatuses.Contains((g.Status ?? string.Empty).Trim()))
                .Sum(g => g.Count);
            var completed = grouped
                .Where(g => !g.IsOrderCancelled && string.Equals((g.Status ?? string.Empty).Trim(), "delivered", StringComparison.OrdinalIgnoreCase))
                .Sum(g => g.Count);

            return new OrderDeliverySummaryDto
            {
                Total = total,
                Active = active,
                Completed = completed
            };
        }

        public async Task <OrderDelivery?> GetByIdAsync(int id)
        {
            return await QueryWithOrder()
                .FirstOrDefaultAsync(o => o.Id == id);

        }
        public async Task <OrderDelivery?> GetByOrderIdAsync(int orderId)
        {
            return await QueryWithOrder()
                .FirstOrDefaultAsync(o=>o.OrderId==orderId);
        }

        // Deliveries assigned to one Delivery Partner.
        public async Task<List<OrderDelivery>> GetByPartnerIdAsync(int partnerId)
        {
            return await QueryWithOrder()
                .AsNoTracking()
                .Where(d => d.DeliveryPartnerId == partnerId)
                .ToListAsync();
        }

        public async Task AddAsync(OrderDelivery orderDelivery)
        {
             await _context.AddAsync(orderDelivery);
        }

        public void Update (OrderDelivery orderDelivery){
            _context.Update(orderDelivery);
        }

        public void Delete(OrderDelivery orderDelivery)
        {
            _context.Remove(orderDelivery);
        }

        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }

    }
}
