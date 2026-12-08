using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using QuickEats.API.Common;
using QuickEats.API.Data;
using QuickEats.API.DTos.Payment;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using System.Threading.Tasks;

namespace QuickEats.API.Repositories
{
    public class PaymentRepository:IPaymentRepository
    {
        private readonly AppDbContext _context;
        public PaymentRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Payment>> GetAllAsync()
        {
            return await _context.Payments
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<PagedResult<Payment>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, string? status = null, string? method = null)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = _context.Payments.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status.Trim(), "All", StringComparison.OrdinalIgnoreCase))
            {
                var normalizedStatus = status.Trim().ToLower();
                query = query.Where(p => p.PaymentStatus.ToLower() == normalizedStatus);
            }

            if (!string.IsNullOrWhiteSpace(method) && !string.Equals(method.Trim(), "All", StringComparison.OrdinalIgnoreCase))
            {
                var normalizedMethod = method.Trim().ToLower();
                query = query.Where(p => p.PaymentMethod.ToLower() == normalizedMethod);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p =>
                    p.Id.ToString().Contains(term) ||
                    p.OrderId.ToString().Contains(term) ||
                    p.PaymentMethod.ToLower().Contains(term) ||
                    p.PaymentStatus.ToLower().Contains(term));
            }

            query = sortBy?.ToLower() switch
            {
                "amount" => sortDesc ? query.OrderByDescending(p => p.Amount) : query.OrderBy(p => p.Amount),
                "paidat" => sortDesc ? query.OrderByDescending(p => p.PaidAt) : query.OrderBy(p => p.PaidAt),
                "status" => sortDesc ? query.OrderByDescending(p => p.PaymentStatus) : query.OrderBy(p => p.PaymentStatus),
                _ => query.OrderByDescending(p => p.PaidAt)
            };

            var totalCount = await query.CountAsync();
            var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            return new PagedResult<Payment>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<PaymentSummaryDto> GetSummaryAsync()
        {
            var grouped = await _context.Payments
                .AsNoTracking()
                .GroupBy(p => new
                {
                    Status = p.PaymentStatus,
                    IsOrderCancelled = p.Order != null && p.Order.Status == "Cancelled"
                })
                .Select(g => new
                {
                    g.Key.Status,
                    g.Key.IsOrderCancelled,
                    Count = g.Count(),
                    Amount = g.Sum(p => p.Amount)
                })
                .ToListAsync();

            var totalCount = grouped.Sum(g => g.Count);
            var totalAmount = grouped
                .Where(g => !g.IsOrderCancelled && (g.Status == "Success" || g.Status == "Completed"))
                .Sum(g => g.Amount);
            var successfulCount = grouped
                .Where(g => !g.IsOrderCancelled && (g.Status == "Success" || g.Status == "Completed"))
                .Sum(g => g.Count);
            var pendingCount = grouped
                .Where(g => g.Status == "Pending" || g.Status == "Refund Pending")
                .Sum(g => g.Count);
            var failedCount = totalCount - successfulCount - pendingCount;

            return new PaymentSummaryDto
            {
                TotalCount = totalCount,
                TotalAmount = totalAmount,
                SuccessfulCount = successfulCount,
                PendingCount = pendingCount,
                FailedCount = failedCount
            };
        }


        public async Task <Payment?> GetByIdAsync(int id)
        {
            return await _context.Payments.FirstOrDefaultAsync(x => x.Id == id);
        }


        public async Task<Payment?> GetByOrderIdAsync(int orderId)
        {
            return await _context.Payments
                .Where(p => p.OrderId == orderId)
                .OrderByDescending(p => p.PaymentStatus == "Success")
                .ThenByDescending(p => p.PaymentStatus == "Refund Pending")
                .ThenByDescending(p => p.PaymentStatus == "Pending")
                .ThenByDescending(p => p.Id)
                .FirstOrDefaultAsync();
        }

        public async Task<IEnumerable<Payment>> GetByUserIdAsync(int userId)
        {
            return await _context.Payments
                .AsNoTracking()
                .Where(p => _context.Orders.Any(o => o.Id == p.OrderId && o.UserId == userId))
                .ToListAsync();
        }


        public async Task AddAsync(Payment payment)
        {
            await _context.Payments.AddAsync(payment);
        }


        public void Update (Payment payment)
        {
            _context.Update(payment);
        }

        public void Delete (Payment payment)
        {
            _context.Remove(payment);
        }



        public async Task<IDbContextTransaction?> BeginSerializableTransactionAsync()
        {
            if (_context.Database.IsRelational())
            {
                return await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            }
            return null;
        }

        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }


    }
}
