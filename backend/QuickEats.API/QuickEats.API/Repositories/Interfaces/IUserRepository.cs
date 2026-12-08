using QuickEats.API.Common;
using QuickEats.API.DTos.User;
using QuickEats.API.Models;

namespace QuickEats.API.Repositories.Interfaces
{
    public interface IUserRepository
    {
        Task<List<User>> GetAllAsync();
        Task<PagedResult<User>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, string? role = null, bool? isActive = null);
        Task<UserSummaryDto> GetSummaryAsync();
        Task<User?> GetByEmailAsync(string email);
        Task AddAsync(User user);
        Task<User?> GetByIdAsync(int id);
        Task<List<DeliveryPartnerSummaryDto>> GetDeliveryPartnersSummaryAsync();
        Task UpdateAsync(User user);
        Task DeleteAsync(User user);
        Task SaveChangesAsync();
    }
}
