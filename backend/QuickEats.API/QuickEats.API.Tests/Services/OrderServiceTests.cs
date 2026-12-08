using Moq;
using QuickEats.API.DTos.Notification;
using QuickEats.API.DTos.Order;
using QuickEats.API.DTos.Payment;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using QuickEats.API.Services.Interfaces;
using Xunit;

namespace QuickEats.API.Tests.Services
{
    public class OrderServiceTests
    {
        private readonly Mock<IOrderRepository> _orderRepoMock;
        private readonly Mock<IMenuRepository> _menuRepoMock;
        private readonly Mock<IRestaurantRepository> _restaurantRepoMock;
        private readonly Mock<IPaymentService> _paymentServiceMock;
        private readonly Mock<INotificationService> _notificationServiceMock;
        private readonly Mock<ICouponRepository> _couponRepoMock;
        private readonly OrderService _orderService;

        public OrderServiceTests()
        {
            _orderRepoMock = new Mock<IOrderRepository>();
            _menuRepoMock = new Mock<IMenuRepository>();
            _restaurantRepoMock = new Mock<IRestaurantRepository>();
            _paymentServiceMock = new Mock<IPaymentService>();
            _notificationServiceMock = new Mock<INotificationService>();
            _couponRepoMock = new Mock<ICouponRepository>();

            _restaurantRepoMock
                .Setup(r => r.GetByIdAsync(It.IsAny<int>()))
                .ReturnsAsync((int id) => new Restaurant
                {
                    Id = id,
                    Name = "Test Kitchen",
                    IsActive = true,
                    DeliveryCharge = 40m,
                    MinimumOrder = 0m
                });

            _menuRepoMock
                .Setup(m => m.GetByIdsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync((IEnumerable<int> ids) =>
                {
                    var dict = new Dictionary<int, MenuItem>();
                    foreach (var id in ids.Distinct())
                    {
                        var item = _menuRepoMock.Object.GetByIdAsync(id).GetAwaiter().GetResult();
                        if (item != null)
                        {
                            dict[id] = item;
                        }
                    }
                    return dict;
                });

            _orderService = new OrderService(
                _orderRepoMock.Object,
                _menuRepoMock.Object,
                _restaurantRepoMock.Object,
                _paymentServiceMock.Object,
                _notificationServiceMock.Object,
                _couponRepoMock.Object,
                null,
                () => new TimeOnly(12, 0));
        }

        [Fact]
        public async Task CreateAsync_ValidItemsWithoutDiscount_CalculatesCorrectTotalAmount()
        {
            // Arrange
            int customerId = 1;
            int restaurantId = 10;
            var menuItem = new MenuItem
            {
                Id = 101,
                RestaurantId = restaurantId,
                Name = "Paneer Butter Masala",
                Price = 150m,
                DiscountPercent = 0
            };

            _menuRepoMock.Setup(m => m.GetByIdAsync(101)).ReturnsAsync(menuItem);

            var createDto = new CreateOrderDto
            {
                RestaurantId = restaurantId,
                DeliveryAddress = "123 Main Street, Bangalore",
                PhoneNumber = "9876543210",
                PaymentMethod = "UPI",
                TotalAmount = 0, // Server recalculates
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 101, Quantity = 2 }
                }
            };

            // Act
            int orderId = await _orderService.CreateAsync(createDto, customerId);

            // Assert: Food 300 + GST 15 + Platform 10 + Delivery 40 (<500) = 365
            _orderRepoMock.Verify(r => r.AddAsync(It.Is<Order>(o =>
                o.UserId == customerId &&
                o.RestaurantId == restaurantId &&
                o.Status == "Pending" &&
                o.TotalAmount == 365m &&
                o.OrderItems.Count == 1 &&
                o.OrderItems.First().UnitPrice == 150m &&
                o.OrderItems.First().TotalPrice == 300m
            )), Times.Once);

            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task CreateAsync_ValidItemsWithDiscount_AppliesDiscountPercentageCorrectly()
        {
            // Arrange
            int customerId = 1;
            int restaurantId = 10;
            var menuItem = new MenuItem
            {
                Id = 102,
                RestaurantId = restaurantId,
                Name = "Veg Biryani Special",
                Price = 200m,
                DiscountPercent = 10 // 10% discount -> unit price 180
            };

            _menuRepoMock.Setup(m => m.GetByIdAsync(102)).ReturnsAsync(menuItem);

            var createDto = new CreateOrderDto
            {
                RestaurantId = restaurantId,
                DeliveryAddress = "456 Tech Park, Hyderabad",
                PhoneNumber = "9123456780",
                PaymentMethod = "Card",
                TotalAmount = 0,
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 102, Quantity = 3 }
                }
            };

            // Act
            int orderId = await _orderService.CreateAsync(createDto, customerId);

            // Assert: unit price = 180, food = 540, GST = 27, Platform = 10, Delivery = 0 (>=500) => 577
            _orderRepoMock.Verify(r => r.AddAsync(It.Is<Order>(o =>
                o.TotalAmount == 577m &&
                o.OrderItems.First().UnitPrice == 180m &&
                o.OrderItems.First().TotalPrice == 540m
            )), Times.Once);
        }

        [Fact]
        public async Task CreateAsync_MenuItemNotFound_ThrowsNotFoundException()
        {
            // Arrange
            _menuRepoMock.Setup(m => m.GetByIdAsync(999)).ReturnsAsync((MenuItem?)null);

            var createDto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "123 Test Street",
                PhoneNumber = "9876543210",
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 999, Quantity = 1 }
                }
            };

            // Act & Assert
            var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
                _orderService.CreateAsync(createDto, userId: 1));

            Assert.Contains("999", ex.Message);
        }

        [Fact]
        public async Task CreateAsync_MenuItemFromDifferentRestaurant_ThrowsBadRequestException()
        {
            // Arrange
            var menuItem = new MenuItem
            {
                Id = 105,
                RestaurantId = 99, // Different restaurant!
                Name = "Cross Restaurant Dish",
                Price = 100m
            };

            _menuRepoMock.Setup(m => m.GetByIdAsync(105)).ReturnsAsync(menuItem);

            var createDto = new CreateOrderDto
            {
                RestaurantId = 10, // Ordering from restaurant 10
                DeliveryAddress = "123 Test Street",
                PhoneNumber = "9876543210",
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 105, Quantity = 1 }
                }
            };

            // Act & Assert
            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.CreateAsync(createDto, userId: 1));

            Assert.Contains("does not belong to the selected restaurant", ex.Message);
        }

        [Fact]
        public async Task UpdateStatusAsync_ValidPendingToConfirmed_UpdatesStatusAndNotifiesCustomer()
        {
            // Arrange
            var existingOrder = new Order
            {
                Id = 42,
                UserId = 7,
                Status = "Pending"
            };

            _orderRepoMock.Setup(r => r.GetByIdAsync(42)).ReturnsAsync(existingOrder);

            var updateDto = new UpdateOrderStatusDto
            {
                Status = "Confirmed"
            };

            // Act
            await _orderService.UpdateStatusAsync(42, updateDto);

            // Assert
            Assert.Equal("Confirmed", existingOrder.Status);
            _orderRepoMock.Verify(r => r.Update(existingOrder), Times.Once);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);

            _notificationServiceMock.Verify(n => n.CreateAsync(It.Is<CreateNotificationDto>(d =>
                d.UserId == 7 &&
                d.Title == "Order Status Updated" &&
                d.Message.Contains("Confirmed")
            )), Times.Once);
        }

        [Fact]
        public async Task UpdateStatusAsync_InvalidTransitionPendingToDelivered_ThrowsBadRequestException()
        {
            // Arrange
            var existingOrder = new Order
            {
                Id = 42,
                UserId = 7,
                Status = "Pending"
            };

            _orderRepoMock.Setup(r => r.GetByIdAsync(42)).ReturnsAsync(existingOrder);

            var updateDto = new UpdateOrderStatusDto
            {
                Status = "Delivered" // Illegal skip from Pending straight to Delivered
            };

            // Act & Assert
            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.UpdateStatusAsync(42, updateDto));

            Assert.Contains("Invalid order status transition", ex.Message);
        }

        [Fact]
        public async Task CancelAsync_OrderOwnedByCustomerAndPending_CancelsSuccessfully()
        {
            // Arrange
            int customerId = 15;
            var order = new Order
            {
                Id = 77,
                UserId = customerId,
                Status = "Pending"
            };

            _orderRepoMock.Setup(r => r.GetByIdAsync(77)).ReturnsAsync(order);

            // Act
            await _orderService.CancelAsync(77, customerId);

            // Assert
            Assert.Equal("Cancelled", order.Status);
            Assert.Equal("Customer", order.CancelledBy);
            _orderRepoMock.Verify(r => r.Update(order), Times.Once);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task CancelAsync_OrderBelongsToDifferentUser_ThrowsForbiddenException()
        {
            // Arrange
            var order = new Order
            {
                Id = 88,
                UserId = 10,
                Status = "Pending"
            };

            _orderRepoMock.Setup(r => r.GetByIdAsync(88)).ReturnsAsync(order);

            // Act & Assert: User 99 tries to cancel User 10's order
            await Assert.ThrowsAsync<ForbiddenException>(() =>
                _orderService.CancelAsync(88, userId: 99));
        }

        [Fact]
        public async Task CancelAsync_OrderAlreadyPreparingOrDelivered_ThrowsBadRequestException()
        {
            // Arrange
            int customerId = 10;
            var order = new Order
            {
                Id = 99,
                UserId = customerId,
                Status = "Preparing" // Cannot cancel once restaurant has started preparing
            };

            _orderRepoMock.Setup(r => r.GetByIdAsync(99)).ReturnsAsync(order);

            // Act & Assert
            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.CancelAsync(99, customerId));

            Assert.Contains("Only Pending or Confirmed orders can be cancelled", ex.Message);
        }

        [Theory]
        [InlineData("ready", "Ready for Pickup")]
        [InlineData("outfordelivery", "Out for Delivery")]
        [InlineData("pickedup", "Picked Up")]
        [InlineData("pending", "Pending")]
        [InlineData("confirmed", "Confirmed")]
        [InlineData("delivered", "Delivered")]
        public void NormalizeStatus_VariousValidInputs_NormalizesToStandardLifecycleNames(string input, string expected)
        {
            // Act
            string normalized = OrderService.NormalizeStatus(input);

            // Assert
            Assert.Equal(expected, normalized);
        }

        [Fact]
        public async Task CreateAsync_IgnoresClientProvidedTotalAmount_CalculatesServerSideTotal()
        {
            // Arrange: Client attempts price tampering by sending TotalAmount = 1.00m
            int customerId = 1;
            int restaurantId = 10;
            var menuItem = new MenuItem
            {
                Id = 105,
                RestaurantId = restaurantId,
                Name = "Gourmet Pizza",
                Price = 500m,
                DiscountPercent = 0
            };

            _menuRepoMock.Setup(m => m.GetByIdAsync(105)).ReturnsAsync(menuItem);

            var createDto = new CreateOrderDto
            {
                RestaurantId = restaurantId,
                DeliveryAddress = "789 Sea View Road, Mumbai",
                PhoneNumber = "9820001122",
                PaymentMethod = "UPI",
                TotalAmount = 1.00m, // Malicious client attempt to pay 1 rupee
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 105, Quantity = 2 }
                }
            };

            // Act
            int orderId = await _orderService.CreateAsync(createDto, customerId);

            // Assert: Server enforces Food 1000 + GST 50 + Platform 10 + Free delivery 0 = 1060m
            _orderRepoMock.Verify(r => r.AddAsync(It.Is<Order>(o =>
                o.TotalAmount == 1060m &&
                o.OrderItems.First().TotalPrice == 1000m
            )), Times.Once);
        }

        [Fact]
        public async Task CreateAsync_ValidCoupon_DeductsDiscountAmountFromServerTotal()
        {
            // Arrange
            int customerId = 1;
            int restaurantId = 10;
            var menuItem = new MenuItem
            {
                Id = 106,
                RestaurantId = restaurantId,
                Name = "North Indian Thali",
                Price = 250m,
                DiscountPercent = 0
            };

            var coupon = new Coupon
            {
                Id = 1,
                Code = "WELCOME50",
                DiscountAmount = 50m,
                MinimumOrderAmount = 200m,
                IsActive = true,
                ExpiryDate = DateTime.UtcNow.AddDays(10)
            };

            _menuRepoMock.Setup(m => m.GetByIdAsync(106)).ReturnsAsync(menuItem);
            _couponRepoMock.Setup(c => c.GetByCodeAsync("WELCOME50")).ReturnsAsync(coupon);

            var createDto = new CreateOrderDto
            {
                RestaurantId = restaurantId,
                DeliveryAddress = "10 Downing Road, Pune",
                PhoneNumber = "9820003344",
                PaymentMethod = "Card",
                CouponCode = "WELCOME50",
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 106, Quantity = 2 } // 250 * 2 = 500
                }
            };

            // Act
            int orderId = await _orderService.CreateAsync(createDto, customerId);

            // Assert: Food 500 + GST 25 + Platform 10 + Free delivery 0 - 50 coupon = 485
            _orderRepoMock.Verify(r => r.AddAsync(It.Is<Order>(o =>
                o.TotalAmount == 485m
            )), Times.Once);
        }

        [Fact]
        public async Task CreateAsync_InvalidOrExpiredCoupon_ThrowsBadRequestException()
        {
            // Arrange
            int customerId = 1;
            int restaurantId = 10;
            var menuItem = new MenuItem
            {
                Id = 107,
                RestaurantId = restaurantId,
                Name = "Masala Dosa",
                Price = 100m,
                DiscountPercent = 0
            };

            var expiredCoupon = new Coupon
            {
                Id = 2,
                Code = "EXPIRED20",
                DiscountAmount = 20m,
                MinimumOrderAmount = 50m,
                IsActive = true,
                ExpiryDate = DateTime.UtcNow.AddDays(-1) // Expired yesterday
            };

            _menuRepoMock.Setup(m => m.GetByIdAsync(107)).ReturnsAsync(menuItem);
            _couponRepoMock.Setup(c => c.GetByCodeAsync("EXPIRED20")).ReturnsAsync(expiredCoupon);

            var createDto = new CreateOrderDto
            {
                RestaurantId = restaurantId,
                DeliveryAddress = "20 MG Road, Bangalore",
                PhoneNumber = "9820005566",
                PaymentMethod = "Cash On Delivery",
                CouponCode = "EXPIRED20",
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 107, Quantity = 1 }
                }
            };

            // Act & Assert
            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.CreateAsync(createDto, customerId));

            Assert.Contains("expired", ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task CreateAsync_CouponMinimumOrderNotMet_ThrowsBadRequestException()
        {
            // Arrange: Order total 100, but coupon requires minimum 300
            int customerId = 1;
            int restaurantId = 10;
            var menuItem = new MenuItem
            {
                Id = 108,
                RestaurantId = restaurantId,
                Name = "Cold Coffee",
                Price = 100m,
                DiscountPercent = 0
            };

            var coupon = new Coupon
            {
                Id = 3,
                Code = "BIGSAVER",
                DiscountAmount = 100m,
                MinimumOrderAmount = 300m,
                IsActive = true,
                ExpiryDate = DateTime.UtcNow.AddDays(5)
            };

            _menuRepoMock.Setup(m => m.GetByIdAsync(108)).ReturnsAsync(menuItem);
            _couponRepoMock.Setup(c => c.GetByCodeAsync("BIGSAVER")).ReturnsAsync(coupon);

            var createDto = new CreateOrderDto
            {
                RestaurantId = restaurantId,
                DeliveryAddress = "50 Park Street, Kolkata",
                PhoneNumber = "9820007788",
                PaymentMethod = "UPI",
                CouponCode = "BIGSAVER",
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 108, Quantity = 1 } // Total 100 < 300
                }
            };

            // Act & Assert
            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.CreateAsync(createDto, customerId));

            Assert.Contains("minimum order amount", ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task CreateAsync_InactiveRestaurant_ThrowsBadRequestException()
        {
            _restaurantRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Restaurant
            {
                Id = 10,
                Name = "Closed Bistro",
                IsActive = false
            });

            var createDto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "123 Main Street",
                PhoneNumber = "9876543210",
                Items = new List<OrderItemDto> { new OrderItemDto { MenuItemId = 101, Quantity = 1 } }
            };

            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.CreateAsync(createDto, userId: 1));

            Assert.Contains("closed or unavailable", ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task CreateAsync_UnavailableMenuItem_ThrowsBadRequestException()
        {
            _menuRepoMock.Setup(m => m.GetByIdAsync(109)).ReturnsAsync(new MenuItem
            {
                Id = 109,
                RestaurantId = 10,
                Name = "Sold Out Burger",
                Price = 200m,
                IsAvailable = false
            });

            var createDto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "123 Main Street",
                PhoneNumber = "9876543210",
                Items = new List<OrderItemDto> { new OrderItemDto { MenuItemId = 109, Quantity = 1 } }
            };

            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.CreateAsync(createDto, userId: 1));

            Assert.Contains("currently unavailable", ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task CreateAsync_BelowMinimumOrder_ThrowsBadRequestException()
        {
            _restaurantRepoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Restaurant
            {
                Id = 10,
                Name = "Minimum Cafe",
                IsActive = true,
                DeliveryCharge = 40m,
                MinimumOrder = 300m
            });

            _menuRepoMock.Setup(m => m.GetByIdAsync(110)).ReturnsAsync(new MenuItem
            {
                Id = 110,
                RestaurantId = 10,
                Name = "Sandwich",
                Price = 120m,
                IsAvailable = true
            });

            var createDto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "123 Main Street",
                PhoneNumber = "9876543210",
                Items = new List<OrderItemDto> { new OrderItemDto { MenuItemId = 110, Quantity = 1 } }
            };

            var ex = await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.CreateAsync(createDto, userId: 1));

            Assert.Contains("Minimum order amount", ex.Message);
        }

        [Fact]
        public async Task UpdateStatusAsync_ValidOutForDeliveryToDelivered_SettlesPendingCodPayment()
        {
            var order = new Order { Id = 55, UserId = 7, Status = "Out for Delivery" };
            _orderRepoMock.Setup(r => r.GetByIdAsync(55)).ReturnsAsync(order);

            await _orderService.UpdateStatusAsync(55, new UpdateOrderStatusDto { Status = "Delivered" });

            Assert.Equal("Delivered", order.Status);
            _paymentServiceMock.Verify(p => p.SettlePendingCodPaymentAsync(55, false), Times.Once);
        }

        [Fact]
        public async Task OverrideStatusAsync_ValidOutForDeliveryToDelivered_SettlesPendingCodPayment()
        {
            var order = new Order { Id = 56, UserId = 7, Status = "Out for Delivery" };
            _orderRepoMock.Setup(r => r.GetByIdAsync(56)).ReturnsAsync(order);

            var result = await _orderService.OverrideStatusAsync(56, "Delivered", "Rider app offline", adminId: 1);

            Assert.Equal("Delivered", result);
            _paymentServiceMock.Verify(p => p.SettlePendingCodPaymentAsync(56, false), Times.Once);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task UpdateStatusAsync_NonDeliveredTransition_DoesNotSettleCodPayment()
        {
            var order = new Order { Id = 57, UserId = 7, Status = "Confirmed" };
            _orderRepoMock.Setup(r => r.GetByIdAsync(57)).ReturnsAsync(order);

            await _orderService.UpdateStatusAsync(57, new UpdateOrderStatusDto { Status = "Preparing" });

            _paymentServiceMock.Verify(p => p.SettlePendingCodPaymentAsync(It.IsAny<int>(), It.IsAny<bool>()), Times.Never);
        }

        [Fact]
        public async Task UpdateStatusAsync_CodPending_OwnerCanConfirm()
        {
            var order = new Order
            {
                Id = 58,
                UserId = 7,
                Status = "Pending",
                PaymentMethod = "Cash On Delivery",
                Payments = new List<Payment>
                {
                    new Payment { Id = 1, OrderId = 58, PaymentMethod = "Cash On Delivery", PaymentStatus = "Pending" }
                }
            };
            _orderRepoMock.Setup(r => r.GetByIdAsync(58)).ReturnsAsync(order);

            await _orderService.UpdateStatusAsync(58, new UpdateOrderStatusDto { Status = "Confirmed" });

            Assert.Equal("Confirmed", order.Status);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Theory]
        [InlineData("UPI", "Pending")]
        [InlineData("UPI", "Failed")]
        [InlineData("Card", "Pending")]
        [InlineData("Card", "Failed")]
        public async Task UpdateStatusAsync_UnpaidOnlineOrder_OwnerCannotConfirm(string method, string paymentStatus)
        {
            var order = new Order
            {
                Id = 59,
                UserId = 7,
                Status = "Pending",
                PaymentMethod = method,
                Payments = new List<Payment>
                {
                    new Payment { Id = 2, OrderId = 59, PaymentMethod = method, PaymentStatus = paymentStatus }
                }
            };
            _orderRepoMock.Setup(r => r.GetByIdAsync(59)).ReturnsAsync(order);
            _paymentServiceMock.Setup(p => p.GetByOrderIdAsync(59))
                .ReturnsAsync(new PaymentResponseDto { OrderId = 59, PaymentMethod = method, PaymentStatus = paymentStatus });

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.UpdateStatusAsync(59, new UpdateOrderStatusDto { Status = "Confirmed" }));

            Assert.Equal("Pending", order.Status);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        }

        [Theory]
        [InlineData("UPI")]
        [InlineData("Card")]
        public async Task UpdateStatusAsync_PaidOnlineOrder_OwnerCanConfirm(string method)
        {
            var order = new Order
            {
                Id = 60,
                UserId = 7,
                Status = "Pending",
                PaymentMethod = method,
                Payments = new List<Payment>
                {
                    new Payment { Id = 3, OrderId = 60, PaymentMethod = method, PaymentStatus = "Success" }
                }
            };
            _orderRepoMock.Setup(r => r.GetByIdAsync(60)).ReturnsAsync(order);

            await _orderService.UpdateStatusAsync(60, new UpdateOrderStatusDto { Status = "Confirmed" });

            Assert.Equal("Confirmed", order.Status);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task UpdateStatusAsync_UpiPending_CancellationRemainsAllowed()
        {
            var order = new Order
            {
                Id = 61,
                UserId = 7,
                Status = "Pending",
                PaymentMethod = "UPI",
                Payments = new List<Payment>
                {
                    new Payment { Id = 4, OrderId = 61, PaymentMethod = "UPI", PaymentStatus = "Pending" }
                }
            };
            _orderRepoMock.Setup(r => r.GetByIdAsync(61)).ReturnsAsync(order);

            await _orderService.UpdateStatusAsync(61, new UpdateOrderStatusDto { Status = "Cancelled" });

            Assert.Equal("Cancelled", order.Status);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Theory]
        [InlineData("Confirmed")]
        [InlineData("Delivered")]
        public async Task OverrideStatusAsync_UnpaidOnlineOrder_CannotBypassPaymentRuleForNonCancelStatus(string targetStatus)
        {
            var order = new Order
            {
                Id = 62,
                UserId = 7,
                Status = targetStatus == "Delivered" ? "Out for Delivery" : "Pending",
                PaymentMethod = "UPI",
                Payments = new List<Payment>
                {
                    new Payment { Id = 5, OrderId = 62, PaymentMethod = "UPI", PaymentStatus = "Pending" }
                }
            };
            _orderRepoMock.Setup(r => r.GetByIdAsync(62)).ReturnsAsync(order);
            _paymentServiceMock.Setup(p => p.GetByOrderIdAsync(62))
                .ReturnsAsync(new PaymentResponseDto { OrderId = 62, PaymentMethod = "UPI", PaymentStatus = "Pending" });

            await Assert.ThrowsAsync<BadRequestException>(() =>
                _orderService.OverrideStatusAsync(62, targetStatus, "Admin test override", adminId: 1));

            _orderRepoMock.Verify(r => r.AddAdminOverrideAsync(It.IsAny<AdminOrderOverride>()), Times.Never);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Never);
        }

        [Fact]
        public async Task OverrideStatusAsync_UnpaidOnlineOrder_CancelRemainsAllowed()
        {
            var order = new Order
            {
                Id = 63,
                UserId = 7,
                Status = "Pending",
                PaymentMethod = "UPI",
                Payments = new List<Payment>
                {
                    new Payment { Id = 6, OrderId = 63, PaymentMethod = "UPI", PaymentStatus = "Pending" }
                }
            };
            _orderRepoMock.Setup(r => r.GetByIdAsync(63)).ReturnsAsync(order);

            var result = await _orderService.OverrideStatusAsync(63, "Cancelled", "Unpaid timeout cancel", adminId: 1);

            Assert.Equal("Cancelled", result);
            _orderRepoMock.Verify(r => r.AddAdminOverrideAsync(It.IsAny<AdminOrderOverride>()), Times.Once);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public void DashboardRevenueFilter_ExcludesCancelledAndUnpaidOnlineOrders_IncludesCodAndPaidOnline()
        {
            var orders = new List<Order>
            {
                new Order { Id = 1, Status = "Confirmed", PaymentMethod = "Cash On Delivery", TotalAmount = 200m },
                new Order { Id = 2, Status = "Cancelled", PaymentMethod = "Cash On Delivery", TotalAmount = 500m },
                new Order
                {
                    Id = 3, Status = "Pending", PaymentMethod = "UPI", TotalAmount = 300m,
                    Payments = new List<Payment> { new Payment { PaymentStatus = "Pending" } }
                },
                new Order
                {
                    Id = 4, Status = "Pending", PaymentMethod = "Card", TotalAmount = 400m,
                    Payments = new List<Payment> { new Payment { PaymentStatus = "Failed" } }
                },
                new Order
                {
                    Id = 5, Status = "Delivered", PaymentMethod = "UPI", TotalAmount = 350m,
                    Payments = new List<Payment> { new Payment { PaymentStatus = "Success" } }
                },
                new Order
                {
                    Id = 6, Status = "Cancelled", PaymentMethod = "UPI", TotalAmount = 150m,
                    Payments = new List<Payment> { new Payment { PaymentStatus = "Success" } }
                }
            };

            var predicate = DashboardRepository.RevenueOrderFilter.Compile();
            var revenue = orders.Where(predicate).Sum(o => o.TotalAmount);

            Assert.Equal(550m, revenue);
        }

        [Fact]
        public async Task CreateAsync_MultipleItems_FetchesMenuItemsInSingleBatchCall()
        {
            var itemsById = new Dictionary<int, MenuItem>
            {
                [201] = new MenuItem { Id = 201, RestaurantId = 10, Name = "Item A", Price = 120m, IsAvailable = true },
                [202] = new MenuItem { Id = 202, RestaurantId = 10, Name = "Item B", Price = 80m, IsAvailable = true }
            };
            _menuRepoMock.Setup(m => m.GetByIdsAsync(It.IsAny<IEnumerable<int>>())).ReturnsAsync(itemsById);

            var createDto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "123 Batch Street",
                PhoneNumber = "9876543210",
                PaymentMethod = "Cash On Delivery",
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 201, Quantity = 1 },
                    new OrderItemDto { MenuItemId = 202, Quantity = 2 }
                }
            };

            await _orderService.CreateAsync(createDto, userId: 1);

            _menuRepoMock.Verify(m => m.GetByIdsAsync(It.Is<IEnumerable<int>>(ids =>
                ids.Contains(201) && ids.Contains(202))), Times.Once);
            _menuRepoMock.Verify(m => m.GetByIdAsync(It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public async Task AdminCancelAsync_CancelsOrderAndPersistsAuditAtomicallyInSingleSaveChanges()
        {
            var order = new Order { Id = 70, UserId = 9, Status = "Confirmed" };
            _orderRepoMock.Setup(r => r.GetByIdAsync(70)).ReturnsAsync(order);

            await _orderService.AdminCancelAsync(70, adminId: 1);

            Assert.Equal("Cancelled", order.Status);
            Assert.Equal("Admin", order.CancelledBy);
            _orderRepoMock.Verify(r => r.AddAdminOverrideAsync(It.Is<AdminOrderOverride>(a =>
                a.OrderId == 70 && a.AdminId == 1 && a.ToStatus == "Cancelled")), Times.Once);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task AdminCancelAsync_CancelsActiveDeliveryAndReconcilesPaymentInSingleSaveChanges()
        {
            var delivery = new OrderDelivery { Id = 15, OrderId = 71, DeliveryStatus = "Assigned" };
            var order = new Order
            {
                Id = 71,
                UserId = 9,
                Status = "Confirmed",
                OrderDeliveries = new List<OrderDelivery> { delivery }
            };
            _orderRepoMock.Setup(r => r.GetByIdAsync(71)).ReturnsAsync(order);

            await _orderService.AdminCancelAsync(71, adminId: 1);

            Assert.Equal("Cancelled", order.Status);
            Assert.Equal("Cancelled", delivery.DeliveryStatus);
            _paymentServiceMock.Verify(p => p.HandleOrderCancellationAsync(71, false), Times.Once);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task OverrideStatusAsync_CancelAssignedOrder_CancelsDeliveryAndCallsCancellationPaymentSync()
        {
            var delivery = new OrderDelivery { Id = 20, OrderId = 72, DeliveryStatus = "Out for Delivery" };
            var order = new Order
            {
                Id = 72,
                UserId = 9,
                Status = "Out for Delivery",
                OrderDeliveries = new List<OrderDelivery> { delivery }
            };
            _orderRepoMock.Setup(r => r.GetByIdAsync(72)).ReturnsAsync(order);

            await _orderService.OverrideStatusAsync(72, "Cancelled", "Rider unreachable", adminId: 1);

            Assert.Equal("Cancelled", order.Status);
            Assert.Equal("Cancelled", delivery.DeliveryStatus);
            _paymentServiceMock.Verify(p => p.HandleOrderCancellationAsync(72, false), Times.Once);
            _orderRepoMock.Verify(r => r.SaveChangesAsync(), Times.Once);
        }

        [Theory]
        [InlineData("upi", "UPI")]
        [InlineData("card", "Card")]
        [InlineData("cash on delivery", "Cash On Delivery")]
        public async Task CreateAsync_ValidPaymentMethodVariants_CanonicalizesMethod(string inputMethod, string expectedCanonical)
        {
            var menuItem = new MenuItem { Id = 101, RestaurantId = 10, Name = "Dosa", Price = 100m, IsAvailable = true };
            _menuRepoMock.Setup(m => m.GetByIdAsync(101)).ReturnsAsync(menuItem);

            var dto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "12 MG Road",
                PhoneNumber = "9876543210",
                PaymentMethod = inputMethod,
                Items = new List<OrderItemDto> { new OrderItemDto { MenuItemId = 101, Quantity = 1 } }
            };

            await _orderService.CreateAsync(dto, userId: 1);

            _orderRepoMock.Verify(r => r.AddAsync(It.Is<Order>(o => o.PaymentMethod == expectedCanonical)), Times.Once);
        }

        [Theory]
        [InlineData("COD")]
        [InlineData("Credit Card")]
        [InlineData("Crypto")]
        [InlineData("")]
        public async Task CreateAsync_UnsupportedPaymentMethod_ThrowsBadRequestException(string invalidMethod)
        {
            var dto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "12 MG Road",
                PhoneNumber = "9876543210",
                PaymentMethod = invalidMethod,
                Items = new List<OrderItemDto> { new OrderItemDto { MenuItemId = 101, Quantity = 1 } }
            };

            await Assert.ThrowsAsync<BadRequestException>(() => _orderService.CreateAsync(dto, userId: 1));
            _orderRepoMock.Verify(r => r.AddAsync(It.IsAny<Order>()), Times.Never);
        }

        [Fact]
        public async Task CreateAsync_OutsideRestaurantOperatingHours_ThrowsBadRequestException()
        {
            var lateNightService = new OrderService(
                _orderRepoMock.Object,
                _menuRepoMock.Object,
                _restaurantRepoMock.Object,
                _paymentServiceMock.Object,
                _notificationServiceMock.Object,
                _couponRepoMock.Object,
                null,
                () => new TimeOnly(23, 30));

            var dto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "12 MG Road",
                PhoneNumber = "9876543210",
                PaymentMethod = "UPI",
                Items = new List<OrderItemDto> { new OrderItemDto { MenuItemId = 101, Quantity = 1 } }
            };

            var ex = await Assert.ThrowsAsync<BadRequestException>(() => lateNightService.CreateAsync(dto, userId: 1));
            Assert.Contains("closed", ex.Message, StringComparison.OrdinalIgnoreCase);

            var earlyMorningService = new OrderService(
                _orderRepoMock.Object,
                _menuRepoMock.Object,
                _restaurantRepoMock.Object,
                _paymentServiceMock.Object,
                _notificationServiceMock.Object,
                _couponRepoMock.Object,
                null,
                () => new TimeOnly(8, 30));

            await Assert.ThrowsAsync<BadRequestException>(() => earlyMorningService.CreateAsync(dto, userId: 1));
        }

        [Fact]
        public async Task CreateAsync_OvernightRestaurantWithinOvernightHours_Succeeds()
        {
            _restaurantRepoMock.Setup(r => r.GetByIdAsync(25))
                .ReturnsAsync(new Restaurant
                {
                    Id = 25,
                    Name = "Midnight Diner",
                    IsActive = true,
                    OpeningTime = "22:00",
                    ClosingTime = "06:00",
                    DeliveryCharge = 40m,
                    MinimumOrder = 0m
                });
            _menuRepoMock.Setup(m => m.GetByIdAsync(501))
                .ReturnsAsync(new MenuItem { Id = 501, RestaurantId = 25, Name = "Roll", Price = 120m, IsAvailable = true });

            var overnightService = new OrderService(
                _orderRepoMock.Object,
                _menuRepoMock.Object,
                _restaurantRepoMock.Object,
                _paymentServiceMock.Object,
                _notificationServiceMock.Object,
                _couponRepoMock.Object,
                null,
                () => new TimeOnly(1, 30));

            var dto = new CreateOrderDto
            {
                RestaurantId = 25,
                DeliveryAddress = "12 MG Road",
                PhoneNumber = "9876543210",
                PaymentMethod = "UPI",
                Items = new List<OrderItemDto> { new OrderItemDto { MenuItemId = 501, Quantity = 1 } }
            };

            await overnightService.CreateAsync(dto, userId: 1);
            _orderRepoMock.Verify(r => r.AddAsync(It.Is<Order>(o => o.RestaurantId == 25)), Times.Once);
        }

        [Fact]
        public async Task CreateAsync_DuplicateMenuItemsExceedingLimitAfterAggregation_ThrowsBadRequestException()
        {
            var menuItem = new MenuItem { Id = 101, RestaurantId = 10, Name = "Idli", Price = 50m, IsAvailable = true };
            _menuRepoMock.Setup(m => m.GetByIdAsync(101)).ReturnsAsync(menuItem);

            var dto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "12 MG Road",
                PhoneNumber = "9876543210",
                PaymentMethod = "Cash On Delivery",
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 101, Quantity = 60 },
                    new OrderItemDto { MenuItemId = 101, Quantity = 50 }
                }
            };

            var ex = await Assert.ThrowsAsync<BadRequestException>(() => _orderService.CreateAsync(dto, userId: 1));
            Assert.Contains("exceed 100", ex.Message, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task CreateAsync_DuplicateItemsAndFractionalDiscount_AggregatesAndRoundsConsistently()
        {
            var menuItem = new MenuItem
            {
                Id = 301,
                RestaurantId = 10,
                Name = "Thali",
                Price = 99.99m,
                DiscountPercent = 10m, // 89.991 -> rounded unit price 89.99
                IsAvailable = true
            };
            _menuRepoMock.Setup(m => m.GetByIdAsync(301)).ReturnsAsync(menuItem);

            var dto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "12 MG Road",
                PhoneNumber = "9876543210",
                PaymentMethod = "UPI",
                Items = new List<OrderItemDto>
                {
                    new OrderItemDto { MenuItemId = 301, Quantity = 2 },
                    new OrderItemDto { MenuItemId = 301, Quantity = 3 }
                }
            };

            await _orderService.CreateAsync(dto, userId: 1);

            // Unit = 89.99 * 5 = 449.95, GST = 22.50, Platform = 10, Delivery = 40 -> 522.45
            _orderRepoMock.Verify(r => r.AddAsync(It.Is<Order>(o =>
                o.OrderItems.Count == 1 &&
                o.OrderItems.First().Quantity == 5 &&
                o.OrderItems.First().UnitPrice == 89.99m &&
                o.OrderItems.First().TotalPrice == 449.95m &&
                o.TotalAmount == 522.45m
            )), Times.Once);
        }

        [Fact]
        public async Task CreateAsync_CouponDiscountEqualOrGreaterThanFoodTotal_ThrowsBadRequestException()
        {
            var menuItem = new MenuItem { Id = 101, RestaurantId = 10, Name = "Wrap", Price = 100m, IsAvailable = true };
            _menuRepoMock.Setup(m => m.GetByIdAsync(101)).ReturnsAsync(menuItem);
            _couponRepoMock.Setup(c => c.GetByCodeAsync("FULLFREE")).ReturnsAsync(new Coupon
            {
                Id = 9,
                Code = "FULLFREE",
                DiscountAmount = 200m,
                MinimumOrderAmount = 100m,
                IsActive = true,
                ExpiryDate = DateTime.UtcNow.AddDays(5)
            });

            var dto = new CreateOrderDto
            {
                RestaurantId = 10,
                DeliveryAddress = "12 MG Road",
                PhoneNumber = "9876543210",
                PaymentMethod = "UPI",
                CouponCode = "FULLFREE",
                Items = new List<OrderItemDto> { new OrderItemDto { MenuItemId = 101, Quantity = 2 } }
            };

            await Assert.ThrowsAsync<BadRequestException>(() => _orderService.CreateAsync(dto, userId: 1));
        }
    }
}
