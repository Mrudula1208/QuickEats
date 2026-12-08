using Moq;
using QuickEats.API.DTos.Notification;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using Xunit;

namespace QuickEats.API.Tests.Services
{
    public class NotificationServiceTests
    {
        private readonly Mock<INotificationRepository> _repoMock;
        private readonly NotificationService _service;

        public NotificationServiceTests()
        {
            _repoMock = new Mock<INotificationRepository>();
            _service = new NotificationService(_repoMock.Object);
        }

        [Fact]
        public async Task GetByUserIdAsync_AndGetUnreadCountAsync_ReturnMappedNotificationsAndCount()
        {
            var timestamp = new DateTime(2026, 5, 1, 10, 0, 0, DateTimeKind.Utc);
            _repoMock.Setup(r => r.GetByUserIdAsync(7)).ReturnsAsync(new List<Notification>
            {
                new Notification { Id = 11, UserId = 7, Title = "Order Confirmed", Message = "Preparing now", NotificationDate = timestamp, IsRead = false },
                new Notification { Id = 12, UserId = 7, Title = "Delivered", Message = "Enjoy your meal", NotificationDate = timestamp.AddMinutes(30), IsRead = true }
            });
            _repoMock.Setup(r => r.GetUnreadCountAsync(7)).ReturnsAsync(1);

            var list = (await _service.GetByUserIdAsync(7)).ToList();
            var unread = await _service.GetUnreadCountAsync(7);

            Assert.Equal(2, list.Count);
            Assert.Equal(11, list[0].NotificationId);
            Assert.Equal("Order Confirmed", list[0].Title);
            Assert.False(list[0].IsRead);
            Assert.True(list[1].IsRead);
            Assert.Equal(1, unread);
        }

        [Fact]
        public async Task MarkAsReadAsync_WhenOwned_UpdatesIsReadAndSaves()
        {
            var entity = new Notification { Id = 5, UserId = 7, IsRead = false };
            _repoMock.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(entity);

            await _service.MarkAsReadAsync(userId: 7, notificationId: 5);

            Assert.True(entity.IsRead);
            _repoMock.Verify(r => r.Update(entity), Times.Once);
            _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task MarkAsReadAsync_WhenMissingOrOwnedByAnotherUser_ThrowsWithoutSaving()
        {
            _repoMock.Setup(r => r.GetByIdAsync(999)).ReturnsAsync((Notification?)null);
            _repoMock.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(new Notification { Id = 5, UserId = 42, IsRead = false });

            await Assert.ThrowsAsync<NotFoundException>(() => _service.MarkAsReadAsync(7, 999));
            await Assert.ThrowsAsync<ForbiddenException>(() => _service.MarkAsReadAsync(7, 5));

            _repoMock.Verify(r => r.Update(It.IsAny<Notification>()), Times.Never);
            _repoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        }

        [Fact]
        public async Task MarkAllAsReadAsync_MarksOnlyUnreadNotificationsAndSavesOnce()
        {
            var unread1 = new Notification { Id = 1, UserId = 7, IsRead = false };
            var alreadyRead = new Notification { Id = 2, UserId = 7, IsRead = true };
            var unread2 = new Notification { Id = 3, UserId = 7, IsRead = false };
            _repoMock.Setup(r => r.GetByUserIdAsync(7)).ReturnsAsync(new List<Notification> { unread1, alreadyRead, unread2 });

            await _service.MarkAllAsReadAsync(7);

            Assert.True(unread1.IsRead);
            Assert.True(unread2.IsRead);
            _repoMock.Verify(r => r.Update(unread1), Times.Once);
            _repoMock.Verify(r => r.Update(unread2), Times.Once);
            _repoMock.Verify(r => r.Update(alreadyRead), Times.Never);
            _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task DeleteAsync_AndClearAllAsync_EnforceOwnershipAndPersistDeletes()
        {
            var owned = new Notification { Id = 1, UserId = 7 };
            var otherUsers = new Notification { Id = 2, UserId = 99 };
            var secondOwned = new Notification { Id = 3, UserId = 7 };

            _repoMock.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(owned);
            _repoMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(otherUsers);
            _repoMock.Setup(r => r.GetByIdAsync(404)).ReturnsAsync((Notification?)null);
            _repoMock.Setup(r => r.GetByUserIdAsync(7)).ReturnsAsync(new List<Notification> { owned, secondOwned });

            await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(7, 404));
            await Assert.ThrowsAsync<ForbiddenException>(() => _service.DeleteAsync(7, 2));

            await _service.DeleteAsync(7, 1);
            _repoMock.Verify(r => r.Delete(owned), Times.Once);
            _repoMock.Verify(r => r.Delete(otherUsers), Times.Never);

            await _service.ClearAllAsync(7);
            _repoMock.Verify(r => r.Delete(secondOwned), Times.Once);
            _repoMock.Verify(r => r.SaveChangesAsync(), Times.Exactly(2));
        }

        [Fact]
        public async Task CreateAsync_CreatesUnreadNotificationForTargetUser()
        {
            await _service.CreateAsync(new CreateNotificationDto
            {
                UserId = 7,
                Title = "Welcome",
                Message = "First order coupon waiting"
            });

            _repoMock.Verify(r => r.AddAsync(It.Is<Notification>(n =>
                n.UserId == 7 &&
                n.Title == "Welcome" &&
                n.Message == "First order coupon waiting" &&
                n.IsRead == false)), Times.Once);
            _repoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }
    }
}
