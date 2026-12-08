using Moq;
using QuickEats.API.DTos.SavedAddress;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using Xunit;

namespace QuickEats.API.Tests.Services
{
    public class SavedAddressServiceTests
    {
        private readonly Mock<ISavedAddressRepository> _addressRepoMock;
        private readonly SavedAddressService _addressService;

        public SavedAddressServiceTests()
        {
            _addressRepoMock = new Mock<ISavedAddressRepository>();
            _addressService = new SavedAddressService(_addressRepoMock.Object);
        }

        [Fact]
        public async Task UpdateAsync_WhenOwnedByUser_UpdatesExistingRecordAndSaves()
        {
            var existing = new SavedAddress
            {
                Id = 5,
                UserId = 10,
                CustomerName = "Old Name",
                PhoneNumber = "9000000000",
                HouseNumber = "1A",
                Area = "Old Street",
                City = "Mumbai",
                State = "Maharashtra",
                Pincode = "400001",
                AddressType = "Home",
                IsDefault = false
            };

            _addressRepoMock.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(existing);
            _addressRepoMock.Setup(r => r.GetByUserIdAsync(10)).ReturnsAsync(new List<SavedAddress> { existing });

            var dto = new CreateAddressDto
            {
                CustomerName = "Aarav Sharma",
                PhoneNumber = "9820112233",
                HouseNumber = "402 Sea Green",
                Area = "Linking Road",
                Landmark = "Near Station",
                City = "Mumbai",
                State = "Maharashtra",
                Pincode = "400050",
                AddressType = "Office",
                IsDefault = true
            };

            await _addressService.UpdateAsync(10, 5, dto);

            Assert.Equal("Aarav Sharma", existing.CustomerName);
            Assert.Equal("402 Sea Green", existing.HouseNumber);
            Assert.Equal("400050", existing.Pincode);
            Assert.Equal("Office", existing.AddressType);
            Assert.True(existing.IsDefault);
            _addressRepoMock.Verify(r => r.Update(existing), Times.Once);
            _addressRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task UpdateAsync_WhenOwnedByAnotherUser_ThrowsForbiddenException()
        {
            var existing = new SavedAddress { Id = 5, UserId = 99 };
            _addressRepoMock.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(existing);

            var dto = new CreateAddressDto
            {
                CustomerName = "Aarav Sharma",
                PhoneNumber = "9820112233",
                HouseNumber = "402 Sea Green",
                Area = "Linking Road",
                City = "Mumbai",
                State = "Maharashtra",
                Pincode = "400050",
                AddressType = "Home"
            };

            await Assert.ThrowsAsync<ForbiddenException>(() =>
                _addressService.UpdateAsync(userId: 10, addressId: 5, dto));

            _addressRepoMock.Verify(r => r.Update(It.IsAny<SavedAddress>()), Times.Never);
        }

        [Fact]
        public async Task UpdateAsync_WhenSettingIsDefaultTrue_ClearsPreviousDefaultAddressFlag()
        {
            var previousDefault = new SavedAddress { Id = 1, UserId = 10, IsDefault = true };
            var targetAddress = new SavedAddress { Id = 2, UserId = 10, IsDefault = false };

            _addressRepoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(targetAddress);
            _addressRepoMock.Setup(r => r.GetByUserIdAsync(10))
                .ReturnsAsync(new List<SavedAddress> { previousDefault, targetAddress });

            var dto = new CreateAddressDto
            {
                CustomerName = "Aarav Sharma",
                PhoneNumber = "9820112233",
                HouseNumber = "Flat 5",
                Area = "MG Road",
                City = "Pune",
                State = "Maharashtra",
                Pincode = "411001",
                AddressType = "Home",
                IsDefault = true
            };

            await _addressService.UpdateAsync(10, 2, dto);

            Assert.False(previousDefault.IsDefault);
            Assert.True(targetAddress.IsDefault);
            _addressRepoMock.Verify(r => r.Update(previousDefault), Times.Once);
            _addressRepoMock.Verify(r => r.Update(targetAddress), Times.Once);
            _addressRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task SetDefaultAsync_WhenCalled_SwitchesDefaultToSelectedAddressOnly()
        {
            var first = new SavedAddress { Id = 1, UserId = 10, IsDefault = true };
            var second = new SavedAddress { Id = 2, UserId = 10, IsDefault = false };

            _addressRepoMock.Setup(r => r.GetByUserIdAsync(10))
                .ReturnsAsync(new List<SavedAddress> { first, second });

            await _addressService.SetDefaultAsync(10, 2);

            Assert.False(first.IsDefault);
            Assert.True(second.IsDefault);
            _addressRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task DeleteAsync_WhenDefaultDeleted_PromotesNextAddressInSingleSaveChanges()
        {
            var defaultAddr = new SavedAddress { Id = 1, UserId = 10, IsDefault = true };
            var fallbackAddr = new SavedAddress { Id = 2, UserId = 10, IsDefault = false };

            _addressRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(defaultAddr);
            _addressRepoMock.Setup(r => r.GetByUserIdAsync(10))
                .ReturnsAsync(new List<SavedAddress> { defaultAddr, fallbackAddr });

            await _addressService.DeleteAsync(10, 1);

            Assert.True(fallbackAddr.IsDefault);
            _addressRepoMock.Verify(r => r.Update(fallbackAddr), Times.Once);
            _addressRepoMock.Verify(r => r.Delete(defaultAddr), Times.Once);
            _addressRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Theory]
        [InlineData("982-011-2233")]
        [InlineData("phone12345")]
        [InlineData("123456789")]
        public async Task CreateAsync_NonDigitOrShortPhone_ThrowsBadRequestException(string phone)
        {
            var dto = new CreateAddressDto
            {
                CustomerName = "Aarav",
                PhoneNumber = phone,
                HouseNumber = "10",
                Area = "MG Road",
                City = "Mumbai",
                State = "MH",
                Pincode = "400001",
                AddressType = "Home"
            };

            await Assert.ThrowsAsync<BadRequestException>(() => _addressService.CreateAsync(10, dto));
        }

        [Fact]
        public async Task DeleteAsync_WhenDefaultDeleted_PromotesLowestIdDeterministically()
        {
            var defaultAddr = new SavedAddress { Id = 1, UserId = 10, IsDefault = true };
            var higherId = new SavedAddress { Id = 9, UserId = 10, IsDefault = false };
            var lowerId = new SavedAddress { Id = 3, UserId = 10, IsDefault = false };

            _addressRepoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(defaultAddr);
            _addressRepoMock.Setup(r => r.GetByUserIdAsync(10))
                .ReturnsAsync(new List<SavedAddress> { higherId, defaultAddr, lowerId });

            await _addressService.DeleteAsync(10, 1);

            Assert.True(lowerId.IsDefault);
            Assert.False(higherId.IsDefault);
        }
    }
}
