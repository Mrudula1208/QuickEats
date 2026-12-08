using QuickEats.API.DTos.Payment;
using QuickEats.API.DTos.RestaurantRating;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services.Interfaces;

namespace QuickEats.API.Services
{
    public class RestaurantRatingService:IRestaurantRatingService
    {
        private readonly IRestaurantRatingRepository _restaurantRatingRepository;
        private readonly IRestaurantRepository _restaurantRepository;
        private readonly IOrderRepository _orderRepository;

        public RestaurantRatingService(
            IRestaurantRatingRepository repository,
            IRestaurantRepository restaurantRepository,
            IOrderRepository orderRepository)
        {
            _restaurantRatingRepository = repository;
            _restaurantRepository = restaurantRepository;
            _orderRepository = orderRepository;
        }

        public async Task<IEnumerable<RestaurantRatingResponseDto>> GetAllAsync()
        {
            var ratings = await _restaurantRatingRepository.GetAllAsync();
            var response = new List<RestaurantRatingResponseDto>();

            foreach (var rating in ratings)
            {
                response.Add(new RestaurantRatingResponseDto
                {
                    Id = rating.Id,
                    RestaurantId = rating.RestaurantId,
                    UserId = rating.UserId,
                    Rating = rating.Rating,
                    Review = rating.Review,
                    CreatedAt = rating.CreatedAt,

                });
            }
            return response; }


        public async Task<RestaurantRatingResponseDto?> GetByIdAsync(int id)
        {
            var rating = await _restaurantRatingRepository.GetByIdAsync(id);

            if (rating == null)
            {
                return null;
            }
            var response = new RestaurantRatingResponseDto
            {
                Id = rating.Id,
                RestaurantId = rating.RestaurantId,
                UserId = rating.UserId,
                Rating = rating.Rating,
                Review = rating.Review,
                CreatedAt = rating.CreatedAt,
            };
            return response;
        }



       public async Task <IEnumerable<RestaurantRatingResponseDto>> GetByRestaurantIdAsync(int restaurantId)
        {
            var ratings = await _restaurantRatingRepository.GetByRestaurantIdAsync(restaurantId);
            var response = new List<RestaurantRatingResponseDto>();

            foreach (var rating in ratings)
            {
                response.Add(new RestaurantRatingResponseDto
                {
                    Id = rating.Id,
                    RestaurantId = rating.RestaurantId,

                    UserId = rating.UserId,
                    Rating = rating.Rating,
                    Review = rating.Review,
                    CreatedAt = rating.CreatedAt,

                });
            }
            return response;
        }





        public async Task AddAsync(CreateRestaurantRatingDto dto, int userId)
        {
            if (dto.Rating < 1 || dto.Rating > 5)
            {
                throw new BadRequestException("Rating must be between 1 and 5.");
            }

            var restaurant = await _restaurantRepository.GetByIdAsync(dto.RestaurantId);
            if (restaurant == null)
            {
                throw new NotFoundException($"Restaurant with Id {dto.RestaurantId} not found.");
            }

            var userOrders = await _orderRepository.GetByUserIdAsync(userId);
            bool hasDeliveredOrder = userOrders.Any(o =>
                o.RestaurantId == dto.RestaurantId &&
                string.Equals(o.Status, "Delivered", StringComparison.OrdinalIgnoreCase));

            if (!hasDeliveredOrder)
            {
                throw new BadRequestException("You can only rate restaurants after your order has been successfully Delivered.");
            }

            if (await _restaurantRatingRepository.HasUserRatedRestaurantAsync(userId, dto.RestaurantId))
            {
                throw new BadRequestException("You have already rated this restaurant.");
            }

            var rating = new RestaurantRating
            {
                RestaurantId = dto.RestaurantId,
                UserId = userId,
                Rating = dto.Rating,
                Review = dto.Review?.Trim() ?? string.Empty,
                CreatedAt = DateTime.UtcNow
            };

            await _restaurantRatingRepository.AddAsync(rating);
            await _restaurantRatingRepository.SaveChangesAsync();
        }


        public async Task DeleteAsync(int id)
        {
            var rating = await _restaurantRatingRepository.GetByIdAsync(id);
            if (rating == null)
            {
                throw new NotFoundException($"Restaurant Rating with Id {id} not found.");

            }
            _restaurantRatingRepository.Delete(rating);
            await _restaurantRatingRepository.SaveChangesAsync();
        }

    }



            }
       
