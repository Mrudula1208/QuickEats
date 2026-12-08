using Microsoft.EntityFrameworkCore;
using QuickEats.API.Common;
using QuickEats.API.Data;
using QuickEats.API.DTos.User;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;

namespace QuickEats.API.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly AppDbContext _context;
        public UserRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<User>> GetAllAsync()
        {
            return await _context.Users
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<PagedResult<User>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, string? role = null, bool? isActive = null)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = _context.Users
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(role) && !string.Equals(role.Trim(), "All", StringComparison.OrdinalIgnoreCase))
            {
                var normalizedRole = role.Trim().ToLower();
                query = query.Where(u => u.Role.ToLower() == normalizedRole);
            }

            if (isActive.HasValue)
            {
                query = query.Where(u => u.IsActive == isActive.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(u =>
                    u.Name.ToLower().Contains(term) ||
                    u.Email.ToLower().Contains(term) ||
                    (u.PhoneNumber != null && u.PhoneNumber.ToLower().Contains(term)));
            }

            query = sortBy?.ToLower() switch
            {
                "name" => sortDesc ? query.OrderByDescending(u => u.Name) : query.OrderBy(u => u.Name),
                "email" => sortDesc ? query.OrderByDescending(u => u.Email) : query.OrderBy(u => u.Email),
                "role" => sortDesc ? query.OrderByDescending(u => u.Role) : query.OrderBy(u => u.Role),
                "isactive" => sortDesc ? query.OrderByDescending(u => u.IsActive) : query.OrderBy(u => u.IsActive),
                "createdat" => sortDesc ? query.OrderByDescending(u => u.CreatedAt) : query.OrderBy(u => u.CreatedAt),
                _ => query.OrderByDescending(u => u.CreatedAt)
            };

            var totalCount = await query.CountAsync();
            var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            return new PagedResult<User>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<UserSummaryDto> GetSummaryAsync()
        {
            var grouped = await _context.Users
                .AsNoTracking()
                .GroupBy(u => u.Role)
                .Select(g => new { Role = g.Key, Count = g.Count() })
                .ToListAsync();

            var total = grouped.Sum(g => g.Count);
            var customers = grouped.Where(g => string.Equals(g.Role, "Customer", StringComparison.OrdinalIgnoreCase)).Sum(g => g.Count);
            var owners = grouped.Where(g => string.Equals(g.Role, "Owner", StringComparison.OrdinalIgnoreCase)).Sum(g => g.Count);
            var admins = grouped.Where(g => string.Equals(g.Role, "Admin", StringComparison.OrdinalIgnoreCase)).Sum(g => g.Count);

            return new UserSummaryDto
            {
                Total = total,
                Customers = customers,
                Owners = owners,
                Admins = admins
            };
        }

        public async Task<User?> GetByEmailAsync(string email)
        {
            return await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
        }

        public async Task<List<DeliveryPartnerSummaryDto>> GetDeliveryPartnersSummaryAsync()
        {
            return await _context.Users
                .AsNoTracking()
                .Where(u => u.Role == "DeliveryPartner" || u.Role == "Delivery Partner")
                .Select(u => new DeliveryPartnerSummaryDto
                {
                    Id = u.Id,
                    Name = u.Name,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    ProfileImageUrl = u.ProfileImageUrl,
                    IsActive = u.IsActive,
                    ActiveDeliveriesCount = _context.OrderDeliveries.Count(d =>
                        d.DeliveryPartnerId == u.Id &&
                        d.DeliveryStatus != "Delivered" &&
                        d.DeliveryStatus != "Cancelled" &&
                        (d.Order == null || d.Order.Status != "Cancelled")),
                    CompletedDeliveriesCount = _context.OrderDeliveries.Count(d => d.DeliveryPartnerId == u.Id && d.DeliveryStatus == "Delivered"),
                    CreatedAt = u.CreatedAt
                })
                .ToListAsync();
        }

        public Task AddAsync(User user)
        {
            _context.Users.Add(user);
            return Task.CompletedTask;
        }

        public async Task<User?> GetByIdAsync(int id)
        {
            return await _context.Users.FirstOrDefaultAsync(u => u.Id == id);
        }

        public Task UpdateAsync(User user)
        {
            _context.Users.Update(user);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(User user)
        {
            _context.Users.Remove(user);
            return Task.CompletedTask;
        }
        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }

    }
}