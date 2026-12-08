using QuickEats.API.Common;
using QuickEats.API.DTos.Menu;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services.Interfaces;

namespace QuickEats.API.Services
{
    public class MenuService : IMenuService
    {
        private readonly IMenuRepository _menuRepository;
        private readonly IReviewService _reviewService;
        private readonly IRestaurantRepository? _restaurantRepository;

        public MenuService(
            IMenuRepository menuRepository,
            IReviewService reviewService,
            IRestaurantRepository? restaurantRepository = null)
        {
            _menuRepository = menuRepository;
            _reviewService = reviewService;
            _restaurantRepository = restaurantRepository;
        }

        // Converts a stored image value (filename or full path) into a full /uploads/ URL.
        private static string GetImageUrl(string imageUrl)
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return string.Empty;

            // Already a full path
            if (imageUrl.StartsWith("/uploads/"))
                return imageUrl;

            // Legacy filename only -> prepend /uploads/menu/
            return $"/uploads/menu/{imageUrl}";
        }

        public async Task<IEnumerable<MenuResponseDto>> GetAllAsync()
        {
            var menuItems = await _menuRepository.GetAllAsync();

            var response = new List<MenuResponseDto>();
            // (3) Loop through every MenuIttem returned from the database.

            foreach (var menuItem in menuItems)

            {     // (4) Convert the MenuItem Entiity into MenuResponseDto.
                response.Add(new MenuResponseDto
                {
                    Id = menuItem.Id,
                    RestaurantId = menuItem.RestaurantId,
                    Name = menuItem.Name,
                    Description = menuItem.Description,
                    Price = menuItem.Price,
                    ImageUrl = GetImageUrl(menuItem.ImageUrl),
                    IsAvailable = menuItem.IsAvailable,
                    Category = menuItem.Category,
                    IsVeg = menuItem.IsVeg,
                    IsBestseller = menuItem.IsBestseller,
                    DiscountPercent = menuItem.DiscountPercent});
        }
            return response;
        
        }

        public async Task<PagedResult<MenuResponseDto>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc)
        {
            var pagedResult = await _menuRepository.GetPagedAsync(page, pageSize, sortBy, sortDesc);

            var response = new List<MenuResponseDto>();

            foreach (var menuItem in pagedResult.Items)
            {
                response.Add(new MenuResponseDto
                {
                    Id = menuItem.Id,
                    RestaurantId = menuItem.RestaurantId,
                    Name = menuItem.Name,
                    Description = menuItem.Description,
                    Price = menuItem.Price,
                    ImageUrl = GetImageUrl(menuItem.ImageUrl),
                    IsAvailable = menuItem.IsAvailable,
                    Category = menuItem.Category,
                    IsVeg = menuItem.IsVeg,
                    IsBestseller = menuItem.IsBestseller,
                    DiscountPercent = menuItem.DiscountPercent
                });
            }

            return new PagedResult<MenuResponseDto>
            {
                Items = response,
                TotalCount = pagedResult.TotalCount,
                Page = pagedResult.Page,
                PageSize = pagedResult.PageSize
            };
        }


        public async Task<IEnumerable<TrendingDishDto>> GetTrendingAsync(int count)
        {
            var menuItems = (await _menuRepository.GetTrendingAsync(count)).ToList();
            if (menuItems.Count == 0)
            {
                return new List<TrendingDishDto>();
            }

            var restaurantIds = menuItems
                .Where(m => m.Restaurant != null)
                .Select(m => m.RestaurantId)
                .Distinct()
                .ToList();

            var ratingsMap = restaurantIds.Count > 0
                ? await _reviewService.GetAverageRatingsAsync(restaurantIds)
                : new Dictionary<int, double>();

            var response = new List<TrendingDishDto>(menuItems.Count);

            foreach (var menuItem in menuItems)
            {
                // Use the owning restaurant's average review rating as the dish rating.
                // Menu items do not have their own rating table, so this is the best
                // real rating data available for a dish.
                var rating = menuItem.Restaurant != null && ratingsMap.TryGetValue(menuItem.RestaurantId, out var avg)
                    ? avg
                    : 0;

                response.Add(new TrendingDishDto
                {
                    Id = menuItem.Id,
                    Name = menuItem.Name,
                    Description = menuItem.Description,
                    Price = menuItem.Price,
                    ImageUrl = GetImageUrl(menuItem.ImageUrl),
                    IsAvailable = menuItem.IsAvailable,
                    Category = menuItem.Category,
                    IsVeg = menuItem.IsVeg,
                    IsBestseller = menuItem.IsBestseller,
                    DiscountPercent = menuItem.DiscountPercent,
                    RestaurantId = menuItem.RestaurantId,
                    RestaurantName = menuItem.Restaurant?.Name ?? string.Empty,
                    Rating = rating,
                    // In the fallback (no order history) this stays 0 and is never fabricated.
                    TotalOrdered = menuItem.TotalOrdered
                });
            }

            return response;
        }

        public async Task<IEnumerable<string>> GetCategoriesAsync()
        {
            return await _menuRepository.GetDistinctCategoriesAsync();
        }

        public async Task<MenuResponseDto?> GetByIdAsync(int id)
        {
            var menuItem = await _menuRepository.GetByIdAsync(id);
            if (menuItem == null)
            {
                return null;
            }
            var response= new MenuResponseDto
            {
                Id = menuItem.Id,
                RestaurantId = menuItem.RestaurantId,
                Name = menuItem.Name,
                Description = menuItem.Description,
                Price = menuItem.Price,
                ImageUrl = GetImageUrl(menuItem.ImageUrl),
                IsAvailable = menuItem.IsAvailable,
                    Category = menuItem.Category,
                    IsVeg = menuItem.IsVeg,
                    IsBestseller = menuItem.IsBestseller,
                    DiscountPercent = menuItem.DiscountPercent};
            return response;
        }


        public async Task <IEnumerable<MenuResponseDto>> GetByRestaurantIdAsync(int restaurantId)
        {
            var menuItems = await _menuRepository.GetByRestaurantIdAsync(restaurantId);
            var response = new List<MenuResponseDto>();
            foreach (var menuItem in menuItems)
            {
                response.Add(new MenuResponseDto
                {
                    Id = menuItem.Id,
                    RestaurantId = menuItem.RestaurantId,
                    Name = menuItem.Name,
                    Description = menuItem.Description,
                    Price = menuItem.Price,
                    ImageUrl = GetImageUrl(menuItem.ImageUrl),
                    IsAvailable = menuItem.IsAvailable,
                    Category = menuItem.Category,
                    IsVeg = menuItem.IsVeg,
                    IsBestseller = menuItem.IsBestseller,
                    DiscountPercent = menuItem.DiscountPercent});
            }
            return response;
        }



        public async Task CreateAsync(CreateMenuDto dto)
        {
            if (_restaurantRepository != null)
            {
                var restaurant = await _restaurantRepository.GetByIdAsync(dto.RestaurantId);
                if (restaurant == null)
                {
                    throw new NotFoundException($"Restaurant with id {dto.RestaurantId} not found.");
                }
            }

            var menuItem = new MenuItem
            {
                RestaurantId = dto.RestaurantId,
                Name = dto.Name,
                Description = dto.Description,
                Price = dto.Price,
                ImageUrl = dto.ImageUrl,
                IsAvailable = dto.IsAvailable,
                Category = dto.Category,
                IsVeg = dto.IsVeg,
                IsBestseller = dto.IsBestseller,
                DiscountPercent = dto.DiscountPercent

            };
            //ask repo to add the new menu item
            await _menuRepository.AddAsync(menuItem);
            await _menuRepository.SaveChangesAsync();
        }


        public async Task UpdateAsync(int id,UpdateMenuDto dto)
        {
            var menuItem=await _menuRepository.GetByIdAsync(id);

            if(menuItem==null)
            {
                throw new NotFoundException($"Menu item with id {id} not found.");
            }

            menuItem.Name = dto.Name;
            menuItem.Description = dto.Description;
            menuItem.Price = dto.Price;
            menuItem.ImageUrl = dto.ImageUrl;
            menuItem.IsAvailable = dto.IsAvailable;
            menuItem.Category = dto.Category;
            menuItem.IsVeg = dto.IsVeg;
            menuItem.IsBestseller = dto.IsBestseller;
            menuItem.DiscountPercent = dto.DiscountPercent;

            _menuRepository.Update(menuItem);
            await _menuRepository.SaveChangesAsync();
        }

        // Toggle the availability of a menu item (Available / Out of Stock).
        public async Task ToggleAvailabilityAsync(int id)
        {
            var menuItem = await _menuRepository.GetByIdAsync(id);
            if (menuItem == null)
                throw new NotFoundException($"Menu item with id {id} not found.");

            menuItem.IsAvailable = !menuItem.IsAvailable;
            _menuRepository.Update(menuItem);
            await _menuRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var menuItem = await _menuRepository.GetByIdAsync(id);
            if (menuItem == null)
            {
                throw new NotFoundException($"Menu item with id {id} not found.");

            }
                _menuRepository.Delete(menuItem);
                await _menuRepository.SaveChangesAsync();
            }


    }
}

