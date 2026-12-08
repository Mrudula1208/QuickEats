using Microsoft.EntityFrameworkCore;
using QuickEats.API.Common;
using QuickEats.API.Data;
using QuickEats.API.DTos.Review;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;

namespace QuickEats.API.Repositories
{
    public class ReviewRepository : IReviewRepository
    {
        private readonly AppDbContext _context;

        public ReviewRepository(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Reviews>> GetAllAsync()
        {
            return await _context.Reviews
                .AsNoTracking()
                .Include(review => review.Customer)
                .Include(review => review.Restaurant)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<PagedResult<Reviews>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, int? rating = null)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = _context.Reviews
                .AsNoTracking()
                .Include(review => review.Customer)
                .Include(review => review.Restaurant)
                .AsQueryable();

            if (rating.HasValue && rating.Value >= 1 && rating.Value <= 5)
            {
                query = query.Where(r => r.Rating == rating.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(r =>
                    (r.Customer != null && r.Customer.Name.ToLower().Contains(term)) ||
                    (r.Restaurant != null && r.Restaurant.Name.ToLower().Contains(term)) ||
                    (r.Comment != null && r.Comment.ToLower().Contains(term)));
            }

            query = sortBy?.ToLower() switch
            {
                "rating" => sortDesc ? query.OrderByDescending(r => r.Rating) : query.OrderBy(r => r.Rating),
                "createdat" => sortDesc ? query.OrderByDescending(r => r.CreatedAt) : query.OrderBy(r => r.CreatedAt),
                _ => query.OrderByDescending(r => r.CreatedAt)
            };

            var totalCount = await query.CountAsync();
            var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

            return new PagedResult<Reviews>
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<ReviewSummaryDto> GetSummaryAsync()
        {
            var grouped = await _context.Reviews
                .AsNoTracking()
                .GroupBy(r => r.Rating)
                .Select(g => new { Rating = g.Key, Count = g.Count() })
                .ToListAsync();

            var activeRestaurantsCount = await _context.Reviews
                .AsNoTracking()
                .Select(r => r.RestaurantId)
                .Distinct()
                .CountAsync();

            var counts = new Dictionary<int, int>
            {
                [5] = 0,
                [4] = 0,
                [3] = 0,
                [2] = 0,
                [1] = 0
            };

            var totalReviews = 0;
            double weightedSum = 0;

            foreach (var entry in grouped)
            {
                var star = Math.Clamp(entry.Rating, 1, 5);
                counts[star] += entry.Count;
                totalReviews += entry.Count;
                weightedSum += entry.Rating * entry.Count;
            }

            return new ReviewSummaryDto
            {
                TotalReviews = totalReviews,
                AverageRating = totalReviews > 0 ? Math.Round(weightedSum / totalReviews, 1) : 0,
                ActiveRestaurantsCount = activeRestaurantsCount,
                RatingCounts = counts
            };
        }

        public async Task<IEnumerable<Reviews>> GetPublicAsync(int? limit)
        {
            var query = _context.Reviews
                .AsNoTracking()
                .Include(review => review.Customer)
                .Include(review => review.Restaurant)
                .Where(r => !string.IsNullOrWhiteSpace(r.Comment))
                .OrderByDescending(r => r.CreatedAt);

            var effectiveLimit = limit.HasValue && limit.Value > 0
                ? Math.Clamp(limit.Value, 1, 100)
                : 50;

            return await query.Take(effectiveLimit).ToListAsync();
        }

        public async Task<Reviews?> GetByIdAsync(int id)
        {
            return await _context.Reviews
                .Include(review => review.Customer)
                .Include(review => review.Restaurant)
                .FirstOrDefaultAsync(review => review.Id == id);
        }

        public async Task<IEnumerable<Reviews>> GetByRestaurantIdAsync(int restaurantId)
        {
            return await _context.Reviews
                .AsNoTracking()
                .Include(review => review.Customer)
                .Include(review => review.Restaurant)
                .Where(review => review.RestaurantId == restaurantId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<IEnumerable<Reviews>> GetByCustomerIdAsync(int customerId)
        {
            return await _context.Reviews
                .AsNoTracking()
                .Include(review => review.Customer)
                .Include(review => review.Restaurant)
                .Where(review => review.CustomerId == customerId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<IEnumerable<Reviews>> GetByOwnerIdAsync(int ownerId)
        {
            return await _context.Reviews
                .AsNoTracking()
                .Include(review => review.Customer)
                .Include(review => review.Restaurant)
                .Where(review => review.Restaurant.OwnerId == ownerId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<double?> GetAverageRatingAsync(int restaurantId)
        {
            return await _context.Reviews
                .Where(review => review.RestaurantId == restaurantId)
                .Select(review => (double?)review.Rating)
                .AverageAsync();
        }

        public async Task<Dictionary<int, double>> GetAverageRatingsAsync(IEnumerable<int> restaurantIds)
        {
            var idList = restaurantIds.Distinct().ToList();
            if (idList.Count == 0)
                return new Dictionary<int, double>();

            return await _context.Reviews
                .Where(r => idList.Contains(r.RestaurantId))
                .GroupBy(r => r.RestaurantId)
                .Select(g => new
                {
                    RestaurantId = g.Key,
                    AverageRating = g.Average(r => (double)r.Rating)
                })
                .ToDictionaryAsync(x => x.RestaurantId, x => x.AverageRating);
        }

        public async Task<int> GetReviewCountAsync(int restaurantId)
        {
            return await _context.Reviews
                .CountAsync(review => review.RestaurantId == restaurantId);
        }

        public async Task<RatingSummaryDto?> GetRatingSummaryAsync(int restaurantId)
        {
            return await _context.Reviews
                .Where(review => review.RestaurantId == restaurantId)
                .GroupBy(review => review.RestaurantId)
                .Select(g => new RatingSummaryDto
                {
                    Average = g.Average(review => (double)review.Rating),
                    Count = g.Count()
                })
                .FirstOrDefaultAsync();
        }

        public async Task AddAsync(Reviews review)
        {
            await _context.Reviews.AddAsync(review);
        }

        public void Delete(Reviews review)
        {
            _context.Reviews.Remove(review);
        }

        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }
    }
}