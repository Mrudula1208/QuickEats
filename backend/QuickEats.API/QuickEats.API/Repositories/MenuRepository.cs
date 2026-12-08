using Microsoft.EntityFrameworkCore;
using QuickEats.API.Common;
using QuickEats.API.Data;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;

namespace QuickEats.API.Repositories
{
    public class MenuRepository : IMenuRepository
    {
        private readonly AppDbContext _context;
        public MenuRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<MenuItem>> GetAllAsync()
        {
            return await _context.MenuItems
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<IEnumerable<MenuItem>> GetTrendingAsync(int count)
        {
            // PRIMARY: real popularity = total ordered quantity per available dish
            // at active restaurants, excluding Cancelled orders.
            var popularIds = await _context.OrderItems
                .AsNoTracking()
                .Where(oi =>
                    oi.Order.Status != "Cancelled" &&
                    oi.MenuItem.IsAvailable &&
                    oi.MenuItem.Restaurant.IsActive)
                .GroupBy(oi => oi.MenuItemId)
                .Select(g => new { MenuItemId = g.Key, TotalOrdered = g.Sum(oi => oi.Quantity) })
                .OrderByDescending(g => g.TotalOrdered)
                .Take(count)
                .ToListAsync();

            // FALLBACK: when no qualifying order history exists yet, return active bestseller
            // dishes first, then most recent available dishes.
            if (popularIds.Count == 0)
            {
                return await _context.MenuItems
                    .AsNoTracking()
                    .Include(m => m.Restaurant)
                    .Where(m => m.IsAvailable && m.Restaurant.IsActive)
                    .OrderByDescending(m => m.IsBestseller)
                    .ThenByDescending(m => m.Id)
                    .Take(count)
                    .ToListAsync();
            }

            var targetIds = popularIds.Select(p => p.MenuItemId).ToList();
            var menuItems = await _context.MenuItems
                .AsNoTracking()
                .Include(m => m.Restaurant)
                .Where(m => targetIds.Contains(m.Id))
                .ToListAsync();

            var menuItemsById = menuItems.ToDictionary(m => m.Id);
            var ordered = new List<MenuItem>();
            foreach (var popular in popularIds)
            {
                if (menuItemsById.TryGetValue(popular.MenuItemId, out var item))
                {
                    item.TotalOrdered = popular.TotalOrdered;
                    ordered.Add(item);
                }
            }

            return ordered;
        }

        public async Task<PagedResult<MenuItem>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = _context.MenuItems
                .AsNoTracking()
                .AsQueryable();

            query = sortBy?.ToLower() switch
            {
                "name" => sortDesc ? query.OrderByDescending(m => m.Name) : query.OrderBy(m => m.Name),
                "price" => sortDesc ? query.OrderByDescending(m => m.Price) : query.OrderBy(m => m.Price),
                "category" => sortDesc ? query.OrderByDescending(m => m.Category) : query.OrderBy(m => m.Category),
                "isavailable" => sortDesc ? query.OrderByDescending(m => m.IsAvailable) : query.OrderBy(m => m.IsAvailable),
                "restaurantid" => sortDesc ? query.OrderByDescending(m => m.RestaurantId) : query.OrderBy(m => m.RestaurantId),
                _ => query.OrderByDescending(m => m.Id)
            };

            var totalCount = await query.CountAsync();
            var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            return new PagedResult<MenuItem>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<MenuItem?> GetByIdAsync(int id)
        {
            return await _context.MenuItems.FirstOrDefaultAsync(m => m.Id == id);
        }

        public async Task<Dictionary<int, MenuItem>> GetByIdsAsync(IEnumerable<int> ids)
        {
            var idList = ids.Distinct().ToList();
            if (idList.Count == 0)
            {
                return new Dictionary<int, MenuItem>();
            }

            return await _context.MenuItems
                .AsNoTracking()
                .Where(m => idList.Contains(m.Id))
                .ToDictionaryAsync(m => m.Id);
        }
      

        public async Task<IEnumerable<MenuItem>> GetByRestaurantIdAsync(int restaurantId)
        {
            return await _context.MenuItems
                .AsNoTracking()
                .Where(m => m.RestaurantId == restaurantId)
                .ToListAsync();
        }

        public async Task<IEnumerable<string>> GetDistinctCategoriesAsync()
        {
            return await _context.MenuItems
                .AsNoTracking()
                .Where(m => !string.IsNullOrWhiteSpace(m.Category))
                .Select(m => m.Category)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();
        }

        public async Task<Dictionary<string, int>> GetCategoryCountsAsync()
        {
            return await _context.MenuItems
                .AsNoTracking()
                .Where(m => !string.IsNullOrEmpty(m.Category))
                .GroupBy(m => m.Category.ToLower())
                .Select(g => new { Category = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Category, x => x.Count);
        }

        public async Task<int> CountByCategoryAsync(string categoryName)
        {
            var normalized = categoryName.Trim().ToLower();
            return await _context.MenuItems
                .AsNoTracking()
                .CountAsync(m => m.Category.ToLower() == normalized);
        }
        public async Task AddAsync(MenuItem menuItem)
        {
            await _context.MenuItems.AddAsync(menuItem);
        }

        public void Update(MenuItem menuItem)
        {
            _context.MenuItems.Update(menuItem);
        }

        public void Delete(MenuItem menuItem)
        {
            _context.MenuItems.Remove(menuItem);
        }


        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }
    }
}

//Returns many objects  → Task<IEnumerable<MenuItem>>

//Returns one object    → Task<MenuItem?>

//Returns nothing (async) → Task

//Returns nothing (normal) → void



//Task
//→ Asynchronous method that returns no data.
//It only tells that the work has completed.

//Example:
//AddAsync()
//SaveChangesAsync()