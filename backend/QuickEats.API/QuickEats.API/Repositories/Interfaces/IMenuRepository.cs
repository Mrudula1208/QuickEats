using QuickEats.API.Common;
using QuickEats.API.Models;

namespace QuickEats.API.Repositories.Interfaces
{
    public interface IMenuRepository
    {
        Task<IEnumerable<MenuItem>> GetAllAsync();

        // Returns the most popular available dishes across active restaurants,
        // ordered by how many times each dish has been ordered.
        Task<IEnumerable<MenuItem>> GetTrendingAsync(int count);

        Task<PagedResult<MenuItem>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc);
        Task<MenuItem?> GetByIdAsync(int id);
        Task<Dictionary<int, MenuItem>> GetByIdsAsync(IEnumerable<int> ids);
        Task<IEnumerable<MenuItem>> GetByRestaurantIdAsync(int restaurantId);
        Task<IEnumerable<string>> GetDistinctCategoriesAsync();
        Task<Dictionary<string, int>> GetCategoryCountsAsync();
        Task<int> CountByCategoryAsync(string categoryName);
        Task AddAsync(MenuItem menuItem);
        void Update(MenuItem menuItem);
        void Delete(MenuItem menuItem);
        Task SaveChangesAsync();
    }
}
