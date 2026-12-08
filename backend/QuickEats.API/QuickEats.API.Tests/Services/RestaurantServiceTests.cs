using Moq;
using QuickEats.API.Common;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using QuickEats.API.Services.Interfaces;
using Xunit;

namespace QuickEats.API.Tests.Services
{
    public class RestaurantServiceTests
    {
        private readonly Mock<IRestaurantRepository> _restaurantRepoMock;
        private readonly Mock<IReviewService> _reviewServiceMock;
        private readonly RestaurantService _restaurantService;

        public RestaurantServiceTests()
        {
            _restaurantRepoMock = new Mock<IRestaurantRepository>();
            _reviewServiceMock = new Mock<IReviewService>();

            _restaurantService = new RestaurantService(
                _restaurantRepoMock.Object,
                _reviewServiceMock.Object);
        }

        [Fact]
        public async Task GetAllAsync_UsesBatchRatingQuery_AndMapsRatingsCorrectly()
        {
            // Arrange
            var restaurants = new List<Restaurant>
            {
                new Restaurant { Id = 1, Name = "Pizza Palace", IsActive = true },
                new Restaurant { Id = 2, Name = "Burger Barn", IsActive = true },
                new Restaurant { Id = 3, Name = "Taco Town", IsActive = true }
            };

            var ratingsMap = new Dictionary<int, double>
            {
                { 1, 4.56 },
                { 2, 3.24 }
                // Restaurant 3 has no ratings in DB
            };

            _restaurantRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(restaurants);

            _reviewServiceMock.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(ratingsMap);

            // Act
            var result = (await _restaurantService.GetAllAsync()).ToList();

            // Assert
            Assert.Equal(3, result.Count);

            // Verify batch rating query was called exactly once for all restaurants (no N+1)
            _reviewServiceMock.Verify(r => r.GetAverageRatingsAsync(
                It.Is<IEnumerable<int>>(ids => ids.SequenceEqual(new[] { 1, 2, 3 }))),
                Times.Once);

            // Ratings must be rounded to 1 decimal place or defaulted to 0
            Assert.Equal(4.6, result.First(r => r.Id == 1).Rating);
            Assert.Equal(3.2, result.First(r => r.Id == 2).Rating);
            Assert.Equal(0, result.First(r => r.Id == 3).Rating);
        }

        [Fact]
        public async Task GetAllAsync_WhenNoRestaurants_ReturnsEmptyList()
        {
            // Arrange
            _restaurantRepoMock.Setup(r => r.GetAllAsync())
                .ReturnsAsync(new List<Restaurant>());

            _reviewServiceMock.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(new Dictionary<int, double>());

            // Act
            var result = (await _restaurantService.GetAllAsync()).ToList();

            // Assert
            Assert.Empty(result);
            _reviewServiceMock.Verify(r => r.GetAverageRatingsAsync(
                It.Is<IEnumerable<int>>(ids => !ids.Any())),
                Times.Once);
        }

        [Fact]
        public async Task GetFeaturedAsync_UsesBatchRatingQuery_AndReturnsMappedDtos()
        {
            // Arrange
            var restaurants = new List<Restaurant>
            {
                new Restaurant { Id = 10, Name = "Featured One", IsActive = true, IsFeatured = true },
                new Restaurant { Id = 20, Name = "Featured Two", IsActive = true, IsFeatured = true }
            };

            _restaurantRepoMock.Setup(r => r.GetFeaturedAsync(2))
                .ReturnsAsync(restaurants);

            _reviewServiceMock.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(new Dictionary<int, double> { { 10, 4.8 }, { 20, 4.2 } });

            // Act
            var result = (await _restaurantService.GetFeaturedAsync(2)).ToList();

            // Assert
            Assert.Equal(2, result.Count);
            _reviewServiceMock.Verify(r => r.GetAverageRatingsAsync(
                It.Is<IEnumerable<int>>(ids => ids.SequenceEqual(new[] { 10, 20 }))),
                Times.Once);

            Assert.Equal(4.8, result.First(r => r.Id == 10).Rating);
            Assert.Equal(4.2, result.First(r => r.Id == 20).Rating);
        }

        [Fact]
        public async Task GetPagedAsync_UsesBatchRatingQuery_OnlyForCurrentPageItems()
        {
            // Arrange
            var pageItems = new List<Restaurant>
            {
                new Restaurant { Id = 101, Name = "Page Resto 1", IsActive = true },
                new Restaurant { Id = 102, Name = "Page Resto 2", IsActive = true }
            };

            var pagedResult = new PagedResult<Restaurant>
            {
                Items = pageItems,
                TotalCount = 50,
                Page = 2,
                PageSize = 2
            };

            _restaurantRepoMock.Setup(r => r.GetPagedAsync(2, 2, "rating", true))
                .ReturnsAsync(pagedResult);

            _reviewServiceMock.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(new Dictionary<int, double> { { 101, 4.9 } });

            // Act
            var result = await _restaurantService.GetPagedAsync(2, 2, "rating", true);

            // Assert
            Assert.Equal(50, result.TotalCount);
            Assert.Equal(2, result.Page);
            Assert.Equal(2, result.PageSize);
            Assert.Equal(2, result.Items.Count);

            // Batch rating query was invoked only for page items (101, 102), not all 50
            _reviewServiceMock.Verify(r => r.GetAverageRatingsAsync(
                It.Is<IEnumerable<int>>(ids => ids.SequenceEqual(new[] { 101, 102 }))),
                Times.Once);

            Assert.Equal(4.9, result.Items.First(r => r.Id == 101).Rating);
            Assert.Equal(0, result.Items.First(r => r.Id == 102).Rating);
        }

        [Fact]
        public async Task GetRecommendedAsync_UsesBatchRatingQuery_AndPreservesDtoValues()
        {
            // Arrange
            var created = new DateTime(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
            var restaurants = new List<Restaurant>
            {
                new Restaurant
                {
                    Id = 7,
                    Name = "Spice Route",
                    Description = "Authentic Indian",
                    Address = "12 MG Road",
                    PhoneNumber = "9876543210",
                    ImageUrl = "spice.jpg",
                    IsActive = true,
                    IsFeatured = true,
                    Latitude = 19.0760,
                    Longitude = 72.8777,
                    OpeningTime = "00:00",
                    ClosingTime = "23:59",
                    DeliveryCharge = 25,
                    MinimumOrder = 150,
                    CreatedAt = created
                },
                new Restaurant
                {
                    Id = 8,
                    Name = "Green Bowl",
                    Description = "Salads",
                    Address = "45 Park St",
                    PhoneNumber = "9123456789",
                    ImageUrl = "/uploads/restaurants/green.png",
                    IsActive = false,
                    IsFeatured = false,
                    DeliveryCharge = 0,
                    MinimumOrder = 100,
                    CreatedAt = created
                }
            };

            _restaurantRepoMock.Setup(r => r.GetRecommendedAsync(12, 6))
                .ReturnsAsync(restaurants);

            _reviewServiceMock.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(new Dictionary<int, double> { { 7, 4.66 } }); // 8 has no rating

            // Act
            var result = (await _restaurantService.GetRecommendedAsync(12, 6)).ToList();

            // Assert
            Assert.Equal(2, result.Count);
            _reviewServiceMock.Verify(r => r.GetAverageRatingsAsync(
                It.Is<IEnumerable<int>>(ids => ids.SequenceEqual(new[] { 7, 8 }))),
                Times.Once);

            var first = result[0];
            Assert.Equal(7, first.Id);
            Assert.Equal("Spice Route", first.Name);
            Assert.Equal("Authentic Indian", first.Description);
            Assert.Equal("12 MG Road", first.Address);
            Assert.Equal("9876543210", first.PhoneNumber);
            Assert.Equal("/uploads/restaurants/spice.jpg", first.ImageUrl);
            Assert.True(first.IsActive);
            Assert.True(first.IsFeatured);
            Assert.Equal(19.0760, first.Latitude);
            Assert.Equal(72.8777, first.Longitude);
            Assert.Null(first.DistanceKm);
            Assert.Equal(25, first.DeliveryCharge);
            Assert.Equal(150, first.MinimumOrder);
            Assert.Equal(created, first.CreatedAt);
            Assert.Equal(4.7, first.Rating);

            var second = result[1];
            Assert.Equal(8, second.Id);
            Assert.Equal("/uploads/restaurants/green.png", second.ImageUrl);
            Assert.False(second.IsActive);
            Assert.False(second.IsOpenNow);
            Assert.Equal(0, second.Rating);
        }

        [Fact]
        public async Task GetRecommendedAsync_WhenEmpty_CallsBatchOnceAndReturnsEmptyList()
        {
            // Arrange
            _restaurantRepoMock.Setup(r => r.GetRecommendedAsync(null, 6))
                .ReturnsAsync(new List<Restaurant>());

            _reviewServiceMock.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(new Dictionary<int, double>());

            // Act
            var result = (await _restaurantService.GetRecommendedAsync(null, 6)).ToList();

            // Assert
            Assert.Empty(result);
            _reviewServiceMock.Verify(r => r.GetAverageRatingsAsync(
                It.Is<IEnumerable<int>>(ids => !ids.Any())),
                Times.Once);
        }

        [Fact]
        public async Task GetNearbyAsync_UsesBatchRatingQueryForSelectedCandidates_AndPreservesDistanceAndDto()
        {
            // Arrange (caller at 19.0760, 72.8777)
            var candidates = new List<Restaurant>
            {
                new Restaurant
                {
                    Id = 1,
                    Name = "Far Outside Radius",
                    Address = "Pune",
                    Latitude = 18.5204,
                    Longitude = 73.8567,
                    IsActive = true
                },
                new Restaurant
                {
                    Id = 2,
                    Name = "Further Inside Radius",
                    Address = "Bandra",
                    ImageUrl = "bandra.jpg",
                    DeliveryCharge = 30,
                    MinimumOrder = 200,
                    Latitude = 19.0600,
                    Longitude = 72.8300,
                    IsActive = true
                },
                new Restaurant
                {
                    Id = 3,
                    Name = "Closest Inside Radius",
                    Address = "Kurla",
                    ImageUrl = "kurla.jpg",
                    DeliveryCharge = 15,
                    MinimumOrder = 99,
                    Latitude = 19.0728,
                    Longitude = 72.8826,
                    IsActive = true
                },
                new Restaurant
                {
                    Id = 4,
                    Name = "Third Inside Radius Excluded By Count",
                    Address = "Powai",
                    Latitude = 19.1350,
                    Longitude = 72.9150,
                    IsActive = true
                }
            };

            _restaurantRepoMock.Setup(r => r.GetWithCoordinatesAsync())
                .ReturnsAsync(candidates);

            _reviewServiceMock.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(new Dictionary<int, double> { { 3, 4.35 } }); // 2 has no rating

            // Act: radius 10 km, take 2 nearest
            var result = (await _restaurantService.GetNearbyAsync(19.0760, 72.8777, 10, 2)).ToList();

            // Assert: sorted nearest first (Id 3 then Id 2), Id 1 outside radius and Id 4 truncated by count=2
            Assert.Equal(2, result.Count);
            Assert.Equal(3, result[0].Id);
            Assert.Equal(2, result[1].Id);

            // Batch rating query called exactly once with ONLY the 2 selected IDs
            _reviewServiceMock.Verify(r => r.GetAverageRatingsAsync(
                It.Is<IEnumerable<int>>(ids => ids.SequenceEqual(new[] { 3, 2 }))),
                Times.Once);

            Assert.NotNull(result[0].DistanceKm);
            Assert.NotNull(result[1].DistanceKm);
            Assert.True(result[0].DistanceKm < result[1].DistanceKm);
            Assert.Equal(4.4, result[0].Rating);
            Assert.Equal(15, result[0].DeliveryCharge);
            Assert.Equal(99, result[0].MinimumOrder);
            Assert.Equal("/uploads/restaurants/kurla.jpg", result[0].ImageUrl);

            Assert.Equal(0, result[1].Rating);
            Assert.Equal(30, result[1].DeliveryCharge);
            Assert.Equal(200, result[1].MinimumOrder);
        }

        [Fact]
        public async Task GetNearbyAsync_WhenNoCandidatesInRadius_CallsBatchOnceWithEmptyIds()
        {
            // Arrange
            var candidates = new List<Restaurant>
            {
                new Restaurant
                {
                    Id = 1,
                    Name = "Distant Place",
                    Latitude = 28.6139,
                    Longitude = 77.2090,
                    IsActive = true
                }
            };

            _restaurantRepoMock.Setup(r => r.GetWithCoordinatesAsync())
                .ReturnsAsync(candidates);

            _reviewServiceMock.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(new Dictionary<int, double>());

            // Act
            var result = (await _restaurantService.GetNearbyAsync(19.0760, 72.8777, 5, 4)).ToList();

            // Assert
            Assert.Empty(result);
            _reviewServiceMock.Verify(r => r.GetAverageRatingsAsync(
                It.Is<IEnumerable<int>>(ids => !ids.Any())),
                Times.Once);
        }

        [Fact]
        public async Task IsOwnerAsync_WhenOwnerMatches_ReturnsTrue()
        {
            // Arrange
            _restaurantRepoMock.Setup(r => r.IsOwnerAsync(5, 42))
                .ReturnsAsync(true);

            // Act
            var result = await _restaurantService.IsOwnerAsync(5, 42);

            // Assert
            Assert.True(result);
            _restaurantRepoMock.Verify(r => r.IsOwnerAsync(5, 42), Times.Once);
        }

        [Fact]
        public async Task IsOwnerAsync_WhenOwnerDoesNotMatch_ReturnsFalse()
        {
            // Arrange
            _restaurantRepoMock.Setup(r => r.IsOwnerAsync(5, 99))
                .ReturnsAsync(false);

            // Act
            var result = await _restaurantService.IsOwnerAsync(5, 99);

            // Assert
            Assert.False(result);
            _restaurantRepoMock.Verify(r => r.IsOwnerAsync(5, 99), Times.Once);
        }

        [Theory]
        [InlineData("09:00", "22:00", true, 8, 59, false)]
        [InlineData("09:00", "22:00", true, 9, 0, true)]
        [InlineData("09:00", "22:00", true, 12, 0, true)]
        [InlineData("09:00", "22:00", true, 22, 0, true)]
        [InlineData("09:00", "22:00", true, 22, 1, false)]
        [InlineData("09:00", "22:00", true, 23, 0, false)]
        [InlineData("22:00", "06:00", true, 21, 59, false)]
        [InlineData("22:00", "06:00", true, 22, 0, true)]
        [InlineData("22:00", "06:00", true, 23, 30, true)]
        [InlineData("22:00", "06:00", true, 2, 0, true)]
        [InlineData("22:00", "06:00", true, 6, 0, true)]
        [InlineData("22:00", "06:00", true, 6, 1, false)]
        [InlineData("22:00", "06:00", true, 14, 0, false)]
        [InlineData("09:00", "09:00", true, 9, 0, false)]
        [InlineData("bad", "22:00", true, 12, 0, false)]
        [InlineData("", "22:00", true, 12, 0, false)]
        public void ComputeIsOpenNow_HandlesNormalOvernightEqualAndInvalidHours(
            string open,
            string close,
            bool isActive,
            int hour,
            int minute,
            bool expected)
        {
            var actual = RestaurantService.ComputeIsOpenNow(open, close, isActive, new TimeOnly(hour, minute));
            Assert.Equal(expected, actual);
        }

        [Fact]
        public void GetIstTimeFromUtc_ConvertsNonIstTimestampsToIndiaStandardTime()
        {
            // 23:00 UTC-05:00 == 04:00 UTC == 09:30 IST (open for 09:00-22:00 even though UTC and UTC-05:00 are outside 09:00-22:00)
            var easternLateNight = new DateTimeOffset(2026, 6, 1, 23, 0, 0, TimeSpan.FromHours(-5));
            var istMorning = RestaurantService.GetIstTimeFromUtc(easternLateNight.UtcDateTime);
            Assert.Equal(new TimeOnly(9, 30), istMorning);
            Assert.True(RestaurantService.ComputeIsOpenNow("09:00", "22:00", true, istMorning));

            // 12:00 UTC-05:00 == 17:00 UTC == 22:30 IST (closed for 09:00-22:00 even though UTC and UTC-05:00 are inside 09:00-22:00)
            var easternNoon = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.FromHours(-5));
            var istLateNight = RestaurantService.GetIstTimeFromUtc(easternNoon.UtcDateTime);
            Assert.Equal(new TimeOnly(22, 30), istLateNight);
            Assert.False(RestaurantService.ComputeIsOpenNow("09:00", "22:00", true, istLateNight));
        }

        [Theory]
        [InlineData("25:00", "22:00")]
        [InlineData("09:00", "abc")]
        [InlineData("09:00", "09:00")]
        public async Task CreateAsync_InvalidOrEqualOperatingHours_ThrowsBadRequestException(string open, string close)
        {
            var dto = new QuickEats.API.DTos.Restaurant.CreateRestaurantDto
            {
                Name = "Test Bistro",
                Address = "101 Main St",
                OpeningTime = open,
                ClosingTime = close
            };

            await Assert.ThrowsAsync<QuickEats.API.Exceptions.BadRequestException>(() =>
                _restaurantService.CreateAsync(dto, ownerId: 1));
        }

        [Fact]
        public async Task GetByOwnerIdAsync_UsesBatchRatingQueryAndPopulatesRatings()
        {
            _restaurantRepoMock.Setup(r => r.GetByOwnerIdAsync(5))
                .ReturnsAsync(new List<Restaurant>
                {
                    new Restaurant { Id = 11, Name = "Owner Rest", IsActive = true, OwnerId = 5 }
                });
            _reviewServiceMock.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(new Dictionary<int, double> { [11] = 4.44 });

            var result = (await _restaurantService.GetByOwnerIdAsync(5)).ToList();

            Assert.Single(result);
            Assert.Equal(4.4, result[0].Rating);
            _reviewServiceMock.Verify(r => r.GetAverageRatingsAsync(It.Is<IEnumerable<int>>(ids => ids.SequenceEqual(new[] { 11 }))), Times.Once);
        }
    }
}
