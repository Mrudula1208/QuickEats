using Moq;
using QuickEats.API.DTos.RestaurantRating;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using Xunit;

namespace QuickEats.API.Tests.Services
{
    public class RestaurantRatingServiceTests
    {
        private readonly Mock<IRestaurantRatingRepository> _ratingRepoMock;
        private readonly Mock<IRestaurantRepository> _restaurantRepoMock;
        private readonly Mock<IOrderRepository> _orderRepoMock;
        private readonly RestaurantRatingService _service;

        public RestaurantRatingServiceTests()
        {
            _ratingRepoMock = new Mock<IRestaurantRatingRepository>();
            _restaurantRepoMock = new Mock<IRestaurantRepository>();
            _orderRepoMock = new Mock<IOrderRepository>();
            _service = new RestaurantRatingService(
                _ratingRepoMock.Object,
                _restaurantRepoMock.Object,
                _orderRepoMock.Object);
        }

        [Fact]
        public async Task AddAsync_WhenCustomerHasNoDeliveredOrder_ThrowsBadRequestException()
        {
            _restaurantRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Restaurant { Id = 10, Name = "Bistro" });
            _orderRepoMock.Setup(o => o.GetByUserIdAsync(5)).ReturnsAsync(new List<Order>
            {
                new Order { Id = 1, UserId = 5, RestaurantId = 10, Status = "Preparing" }
            });

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _service.AddAsync(new CreateRestaurantRatingDto { RestaurantId = 10, Rating = 5, Review = "Great" }, 5));

            _ratingRepoMock.Verify(r => r.AddAsync(It.IsAny<RestaurantRating>()), Times.Never);
        }

        [Fact]
        public async Task AddAsync_WhenDuplicateRatingExists_ThrowsBadRequestException()
        {
            _restaurantRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Restaurant { Id = 10, Name = "Bistro" });
            _orderRepoMock.Setup(o => o.GetByUserIdAsync(5)).ReturnsAsync(new List<Order>
            {
                new Order { Id = 1, UserId = 5, RestaurantId = 10, Status = "Delivered" }
            });
            _ratingRepoMock.Setup(r => r.HasUserRatedRestaurantAsync(5, 10)).ReturnsAsync(true);

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _service.AddAsync(new CreateRestaurantRatingDto { RestaurantId = 10, Rating = 4, Review = "Again" }, 5));

            _ratingRepoMock.Verify(r => r.AddAsync(It.IsAny<RestaurantRating>()), Times.Never);
        }

        [Fact]
        public async Task AddAsync_WhenDeliveredOrderAndNotPreviouslyRated_SavesRating()
        {
            _restaurantRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Restaurant { Id = 10, Name = "Bistro" });
            _orderRepoMock.Setup(o => o.GetByUserIdAsync(5)).ReturnsAsync(new List<Order>
            {
                new Order { Id = 1, UserId = 5, RestaurantId = 10, Status = "Delivered" }
            });
            _ratingRepoMock.Setup(r => r.HasUserRatedRestaurantAsync(5, 10)).ReturnsAsync(false);

            await _service.AddAsync(new CreateRestaurantRatingDto { RestaurantId = 10, Rating = 5, Review = "Tasty" }, 5);

            _ratingRepoMock.Verify(r => r.AddAsync(It.Is<RestaurantRating>(rt =>
                rt.UserId == 5 &&
                rt.RestaurantId == 10 &&
                rt.Rating == 5 &&
                rt.Review == "Tasty"
            )), Times.Once);
            _ratingRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }
    }
}
