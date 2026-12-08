using Moq;
using QuickEats.API.DTos.Coupon;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using Xunit;

namespace QuickEats.API.Tests.Services
{
    public class CouponServiceTests
    {
        private readonly Mock<ICouponRepository> _repoMock;
        private readonly CouponService _service;

        public CouponServiceTests()
        {
            _repoMock = new Mock<ICouponRepository>();
            _service = new CouponService(_repoMock.Object);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("AB")]
        [InlineData("ABCDEFGHIJKLMNOPQRSTU")]
        [InlineData("SAVE-20")]
        [InlineData("SAVE 20")]
        public async Task CreateAsync_InvalidCodeLengthOrFormat_ThrowsBadRequestException(string invalidCode)
        {
            await Assert.ThrowsAsync<BadRequestException>(() =>
                _service.CreateAsync(new CreateCouponDto
                {
                    CouponCode = invalidCode,
                    MinimumOrderAmount = 200m,
                    DiscountAmount = 50m,
                    ExpiryDate = DateTime.UtcNow.AddDays(5),
                    IsActive = true
                }));

            _repoMock.Verify(r => r.AddAsync(It.IsAny<Coupon>()), Times.Never);
        }

        [Theory]
        [InlineData(0, 10)]
        [InlineData(-50, 10)]
        [InlineData(200, 0)]
        [InlineData(200, -10)]
        [InlineData(200, 200)]
        [InlineData(200, 250)]
        public async Task CreateAsync_InvalidAmounts_ThrowsBadRequestException(decimal minOrder, decimal discount)
        {
            _repoMock.Setup(r => r.GetByCodeAsync("VALID50")).ReturnsAsync((Coupon?)null);

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _service.CreateAsync(new CreateCouponDto
                {
                    CouponCode = "VALID50",
                    MinimumOrderAmount = minOrder,
                    DiscountAmount = discount,
                    ExpiryDate = DateTime.UtcNow.AddDays(5),
                    IsActive = true
                }));

            _repoMock.Verify(r => r.AddAsync(It.IsAny<Coupon>()), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_PastExpiryDate_ThrowsBadRequestException()
        {
            _repoMock.Setup(r => r.GetByCodeAsync("OLD50")).ReturnsAsync((Coupon?)null);

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _service.CreateAsync(new CreateCouponDto
                {
                    CouponCode = "old50",
                    MinimumOrderAmount = 200m,
                    DiscountAmount = 50m,
                    ExpiryDate = DateTime.UtcNow.AddMinutes(-5),
                    IsActive = true
                }));

            _repoMock.Verify(r => r.AddAsync(It.IsAny<Coupon>()), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_ValidCoupon_NormalizesCodeToUppercaseAndSaves()
        {
            _repoMock.Setup(r => r.GetByCodeAsync("SAVE50")).ReturnsAsync((Coupon?)null);
            var futureExpiry = DateTime.UtcNow.AddDays(10);

            await _service.CreateAsync(new CreateCouponDto
            {
                CouponCode = "  save50  ",
                Description = "Flat 50 off",
                MinimumOrderAmount = 300m,
                DiscountAmount = 50m,
                ExpiryDate = futureExpiry,
                IsActive = true
            });

            _repoMock.Verify(r => r.AddAsync(It.Is<Coupon>(c =>
                c.Code == "SAVE50" &&
                c.MinimumOrderAmount == 300m &&
                c.DiscountAmount == 50m &&
                c.IsActive == true &&
                c.ExpiryDate.Kind == DateTimeKind.Utc)), Times.Once);
            _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task GetByCodeAsync_ReturnsNullWhenMissing_AndMapsUtcExpiryWhenFound()
        {
            _repoMock.Setup(r => r.GetByCodeAsync("MISSING")).ReturnsAsync((Coupon?)null);
            var unspecifiedDate = new DateTime(2027, 1, 15, 12, 0, 0, DateTimeKind.Unspecified);
            _repoMock.Setup(r => r.GetByCodeAsync("FOUND10")).ReturnsAsync(new Coupon
            {
                Id = 3,
                Code = "FOUND10",
                Description = "10 off",
                MinimumOrderAmount = 100m,
                DiscountAmount = 10m,
                ExpiryDate = unspecifiedDate,
                IsActive = false
            });

            Assert.Null(await _service.GetByCodeAsync("MISSING"));
            var found = await _service.GetByCodeAsync("FOUND10");
            Assert.NotNull(found);
            Assert.Equal("FOUND10", found!.CouponCode);
            Assert.False(found.IsActive);
            Assert.Equal(DateTimeKind.Utc, found.ExpiryDate.Kind);
        }

        [Fact]
        public async Task UpdateAsync_HandlesNotFoundDuplicateAndValidUpdates()
        {
            _repoMock.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((Coupon?)null);
            await Assert.ThrowsAsync<NotFoundException>(() =>
                _service.UpdateAsync(999, new UpdateCouponDto { CouponCode = "SAVE20", MinimumOrderAmount = 200m, DiscountAmount = 20m }));

            var existing = new Coupon { Id = 5, Code = "OLD20", MinimumOrderAmount = 200m, DiscountAmount = 20m };
            _repoMock.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(existing);
            _repoMock.Setup(r => r.GetByCodeAsync("TAKEN")).ReturnsAsync(new Coupon { Id = 6, Code = "TAKEN" });
            _repoMock.Setup(r => r.GetByCodeAsync("NEW25")).ReturnsAsync((Coupon?)null);

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _service.UpdateAsync(5, new UpdateCouponDto { CouponCode = "taken", MinimumOrderAmount = 200m, DiscountAmount = 25m }));

            var newExpiry = DateTime.UtcNow.AddDays(30);
            await _service.UpdateAsync(5, new UpdateCouponDto
            {
                CouponCode = "new25",
                Description = "Updated",
                MinimumOrderAmount = 250m,
                DiscountAmount = 25m,
                ExpiryDate = newExpiry,
                IsActive = false
            });

            Assert.Equal("NEW25", existing.Code);
            Assert.Equal(250m, existing.MinimumOrderAmount);
            Assert.Equal(25m, existing.DiscountAmount);
            Assert.False(existing.IsActive);
            _repoMock.Verify(r => r.Update(existing), Times.Once);
            _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task DeleteAsync_ThrowsNotFoundWhenMissing_AndDeletesWhenPresent()
        {
            _repoMock.Setup(r => r.GetByIdAsync(404)).ReturnsAsync((Coupon?)null);
            await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(404));

            var coupon = new Coupon { Id = 8, Code = "DEL10" };
            _repoMock.Setup(r => r.GetByIdAsync(8)).ReturnsAsync(coupon);

            await _service.DeleteAsync(8);

            _repoMock.Verify(r => r.Delete(coupon), Times.Once);
            _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }
    }
}
