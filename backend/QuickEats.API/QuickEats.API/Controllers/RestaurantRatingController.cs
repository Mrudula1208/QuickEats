using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using QuickEats.API.DTos.RestaurantRating;
using QuickEats.API.Services.Interfaces;
using System.Security.Claims;

namespace QuickEats.API.Controllers
{
    /// <summary>
    /// Restaurant star ratings submitted by customers.
    /// </summary>
    [Tags("Restaurant Ratings")]
    [Authorize]

    [Route("api/[controller]")]
    [ApiController]
    public class RestaurantRatingController : ControllerBase
    {
        private readonly IRestaurantRatingService _restaurantRatingService;
        private readonly IRestaurantService _restaurantService;
        public RestaurantRatingController(IRestaurantRatingService restaurantRatingService, IRestaurantService restaurantService)
        {
            _restaurantRatingService = restaurantRatingService;
            _restaurantService = restaurantService;
        }

        /// <summary>
        /// Gets all restaurant ratings (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var ratings = await _restaurantRatingService.GetAllAsync();
            return Ok(ratings);
        }

        /// <summary>
        /// Gets a single rating by id (Admin or the Customer who submitted it).
        /// </summary>
        /// <param name="id">Rating id.</param>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var rating = await _restaurantRatingService.GetByIdAsync(id);
            if (rating == null)
            {
                return NotFound("Restaurant rating not found.");
            }

            if (User.IsInRole("Admin"))
            {
                return Ok(rating);
            }

            if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var currentUserId) ||
                rating.UserId != currentUserId)
            {
                return Forbid();
            }

            return Ok(rating);
        }

        /// <summary>
        /// Gets the rating of one restaurant.
        /// </summary>
        /// <param name="restaurantId">Restaurant id.</param>
        [AllowAnonymous]
        [HttpGet("restaurant/{restaurantId}")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task <IActionResult> GetByRestaurantId(int restaurantId)
        {
            var ratings = await _restaurantRatingService.GetByRestaurantIdAsync(restaurantId);
            if (User.IsInRole("Admin"))
            {
                return Ok(ratings);
            }

            // Omit UserId from anonymous public rating responses.
            var publicRatings = ratings.Select(r => new
            {
                r.Id,
                r.RestaurantId,
                r.Rating,
                r.Review,
                r.CreatedAt
            });
            return Ok(publicRatings);
        }

        /// <summary>
        /// Rates a restaurant (Customer only). The customer id comes from the JWT token.
        /// </summary>
        /// <param name="dto">Restaurant id and rating value.</param>
        [Authorize(Roles = "Customer")]
        [HttpPost]
        public async Task<IActionResult> Create(CreateRestaurantRatingDto dto)
        {
            if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
                return Forbid();

            await _restaurantRatingService.AddAsync(dto, userId);

            return Ok("Restaurant Rating created successfully.");
        }

        /// <summary>
        /// Deletes a rating (Customer only). The customer can only delete their own ratings.
        /// </summary>
        /// <param name="id">Rating id.</param>
        [Authorize(Roles = "Customer")]
        [HttpDelete("{id}")]
        public async Task  <IActionResult> Delete (int id)
        {
            var rating = await _restaurantRatingService.GetByIdAsync(id);
            if (rating == null)
                return NotFound("Rating not found.");

            if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var currentUserId))
                return Forbid();

            if (rating.UserId != currentUserId)
                return Forbid();

            await _restaurantRatingService.DeleteAsync(id);
            return Ok("Restaurant Rating deleted successfully.");
        }

        // Check whether the logged in Owner owns this restaurant.
        private async Task<bool> IsOwnerOfRestaurant(int restaurantId)
        {
            var ownerIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(ownerIdClaim, out var ownerId))
                return false;

            return await _restaurantService.IsOwnerAsync(restaurantId, ownerId);
        }

    }
}
