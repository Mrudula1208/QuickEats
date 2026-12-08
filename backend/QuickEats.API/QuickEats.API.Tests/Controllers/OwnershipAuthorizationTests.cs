using System.Security.Claims;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using QuickEats.API.Controllers;
using QuickEats.API.DTos.Auth;
using QuickEats.API.DTos.Favorite;
using QuickEats.API.DTos.Menu;
using QuickEats.API.DTos.Order;
using QuickEats.API.DTos.OrderDelivery;
using QuickEats.API.DTos.Payment;
using QuickEats.API.DTos.Restaurant;
using QuickEats.API.DTos.RestaurantRating;
using QuickEats.API.DTos.Review;
using QuickEats.API.DTos.SavedAddress;
using QuickEats.API.DTos.Wishlist;
using QuickEats.API.Services.Interfaces;
using Xunit;

namespace QuickEats.API.Tests.Controllers
{
    public class OwnershipAuthorizationTests
    {
        private static ClaimsPrincipal CreateUserPrincipal(string role, string? userId = null)
        {
            var claims = new List<Claim> { new Claim(ClaimTypes.Role, role) };
            if (userId != null)
            {
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
            }
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
        }

        private static ControllerContext CreateControllerContext(string role, string? userId = null)
        {
            return new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = CreateUserPrincipal(role, userId)
                }
            };
        }

        [Fact]
        public async Task RestaurantController_Update_WhenOwnerDoesNotOwnRestaurant_ReturnsForbid()
        {
            var restaurantService = new Mock<IRestaurantService>();
            restaurantService.Setup(s => s.IsOwnerAsync(10, 200)).ReturnsAsync(false);

            var controller = new RestaurantController(restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Owner", "200")
            };

            var result = await controller.Update(10, new UpdateRestaurantDto { Name = "Updated" });

            Assert.IsType<ForbidResult>(result);
            restaurantService.Verify(s => s.UpdateAsync(It.IsAny<int>(), It.IsAny<UpdateRestaurantDto>()), Times.Never);
        }

        [Fact]
        public async Task RestaurantController_Delete_WhenOwnerDoesNotOwnRestaurant_ReturnsForbid()
        {
            var restaurantService = new Mock<IRestaurantService>();
            restaurantService.Setup(s => s.IsOwnerAsync(10, 200)).ReturnsAsync(false);

            var controller = new RestaurantController(restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Owner", "200")
            };

            var result = await controller.Delete(10);

            Assert.IsType<ForbidResult>(result);
            restaurantService.Verify(s => s.DeleteAsync(It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public async Task RestaurantController_ToggleStatus_WhenClaimMissingOrInvalid_ReturnsForbidWithoutException()
        {
            var restaurantService = new Mock<IRestaurantService>();

            var controllerMissingClaim = new RestaurantController(restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Owner", null)
            };
            var controllerInvalidClaim = new RestaurantController(restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Owner", "not-an-int")
            };

            Assert.IsType<ForbidResult>(await controllerMissingClaim.ToggleStatus(10));
            Assert.IsType<ForbidResult>(await controllerInvalidClaim.ToggleStatus(10));
            restaurantService.Verify(s => s.IsOwnerAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
            restaurantService.Verify(s => s.ToggleActiveStatusAsync(It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public async Task RestaurantController_Update_WhenAdmin_AllowsAccessWithoutOwnershipCheck()
        {
            var restaurantService = new Mock<IRestaurantService>();
            var controller = new RestaurantController(restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Admin", "1")
            };

            var result = await controller.Update(10, new UpdateRestaurantDto { Name = "Admin Updated" });

            Assert.IsType<OkObjectResult>(result);
            restaurantService.Verify(s => s.IsOwnerAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
            restaurantService.Verify(s => s.UpdateAsync(10, It.IsAny<UpdateRestaurantDto>()), Times.Once);
        }

        [Fact]
        public async Task MenuController_CreateUpdateDeleteToggle_WhenOwnerDoesNotOwnRestaurant_ReturnsForbid()
        {
            var menuService = new Mock<IMenuService>();
            var restaurantService = new Mock<IRestaurantService>();

            menuService.Setup(m => m.GetByIdAsync(55))
                .ReturnsAsync(new MenuResponseDto { Id = 55, RestaurantId = 10 });
            restaurantService.Setup(r => r.IsOwnerAsync(10, 200)).ReturnsAsync(false);

            var controller = new MenuController(menuService.Object, restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Owner", "200")
            };

            Assert.IsType<ForbidResult>(await controller.Create(new CreateMenuDto { RestaurantId = 10, Name = "Burger", Price = 100 }));
            Assert.IsType<ForbidResult>(await controller.Update(55, new UpdateMenuDto { Name = "Burger", Price = 120 }));
            Assert.IsType<ForbidResult>(await controller.Delete(55));
            Assert.IsType<ForbidResult>(await controller.ToggleAvailability(55));

            menuService.Verify(m => m.CreateAsync(It.IsAny<CreateMenuDto>()), Times.Never);
            menuService.Verify(m => m.UpdateAsync(It.IsAny<int>(), It.IsAny<UpdateMenuDto>()), Times.Never);
            menuService.Verify(m => m.DeleteAsync(It.IsAny<int>()), Times.Never);
            menuService.Verify(m => m.ToggleAvailabilityAsync(It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public async Task MenuController_Create_WhenAdmin_AllowsAccessWithoutOwnershipCheck()
        {
            var menuService = new Mock<IMenuService>();
            var restaurantService = new Mock<IRestaurantService>();

            var controller = new MenuController(menuService.Object, restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Admin", "1")
            };

            var result = await controller.Create(new CreateMenuDto { RestaurantId = 10, Name = "Burger", Price = 100 });

            Assert.IsType<OkObjectResult>(result);
            restaurantService.Verify(r => r.IsOwnerAsync(It.IsAny<int>(), It.IsAny<int>()), Times.Never);
            menuService.Verify(m => m.CreateAsync(It.IsAny<CreateMenuDto>()), Times.Once);
        }

        [Fact]
        public async Task OrderController_GetByIdAndUpdateStatus_WhenOwnerDoesNotOwnRestaurant_ReturnsForbid()
        {
            var orderService = new Mock<IOrderService>();
            var restaurantService = new Mock<IRestaurantService>();
            var deliveryService = new Mock<IOrderDeliveryService>();

            orderService.Setup(o => o.GetByIdAsync(77))
                .ReturnsAsync(new OrderResponseDto { Id = 77, RestaurantId = 10, UserId = 500, Status = "Pending" });
            restaurantService.Setup(r => r.IsOwnerAsync(10, 200)).ReturnsAsync(false);

            var controller = new OrderController(orderService.Object, restaurantService.Object, deliveryService.Object)
            {
                ControllerContext = CreateControllerContext("Owner", "200")
            };

            Assert.IsType<ForbidResult>(await controller.GetByIdAsync(77));
            Assert.IsType<ForbidResult>(await controller.UpdateStatus(77, new UpdateOrderStatusDto { Status = "Confirmed" }));
            orderService.Verify(o => o.UpdateStatusAsync(It.IsAny<int>(), It.IsAny<UpdateOrderStatusDto>()), Times.Never);
        }

        [Fact]
        public async Task OrderController_GetById_WhenClaimMissingOrAdmin_BehavesSafely()
        {
            var orderService = new Mock<IOrderService>();
            var restaurantService = new Mock<IRestaurantService>();
            var deliveryService = new Mock<IOrderDeliveryService>();

            var dto = new OrderResponseDto { Id = 77, RestaurantId = 10, UserId = 500 };
            orderService.Setup(o => o.GetByIdAsync(77)).ReturnsAsync(dto);

            var ownerWithoutClaim = new OrderController(orderService.Object, restaurantService.Object, deliveryService.Object)
            {
                ControllerContext = CreateControllerContext("Owner", null)
            };
            Assert.IsType<ForbidResult>(await ownerWithoutClaim.GetByIdAsync(77));

            var adminController = new OrderController(orderService.Object, restaurantService.Object, deliveryService.Object)
            {
                ControllerContext = CreateControllerContext("Admin", null)
            };
            var adminResult = await adminController.GetByIdAsync(77);
            Assert.IsType<OkObjectResult>(adminResult);
        }

        [Fact]
        public async Task PaymentController_GetByIdAndGetByOrderId_WhenOwnerDoesNotOwnRestaurant_ReturnsForbid()
        {
            var paymentService = new Mock<IPaymentService>();
            var orderService = new Mock<IOrderService>();
            var restaurantService = new Mock<IRestaurantService>();

            var payment = new PaymentResponseDto { Id = 88, OrderId = 77, Amount = 300 };
            paymentService.Setup(p => p.GetByIdAsync(88)).ReturnsAsync(payment);
            paymentService.Setup(p => p.GetByOrderIdAsync(77)).ReturnsAsync(payment);
            orderService.Setup(o => o.GetByIdAsync(77))
                .ReturnsAsync(new OrderResponseDto { Id = 77, RestaurantId = 10, UserId = 500 });
            restaurantService.Setup(r => r.IsOwnerAsync(10, 200)).ReturnsAsync(false);

            var controller = new PaymentController(paymentService.Object, orderService.Object, restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Owner", "200")
            };

            Assert.IsType<ForbidResult>(await controller.GetById(88));
            Assert.IsType<ForbidResult>(await controller.GetByOrderId(77));
        }

        [Fact]
        public async Task PaymentController_GetById_WhenClaimMissingOrAdmin_BehavesSafely()
        {
            var paymentService = new Mock<IPaymentService>();
            var orderService = new Mock<IOrderService>();
            var restaurantService = new Mock<IRestaurantService>();

            var payment = new PaymentResponseDto { Id = 88, OrderId = 77, Amount = 300 };
            paymentService.Setup(p => p.GetByIdAsync(88)).ReturnsAsync(payment);

            var ownerInvalidClaim = new PaymentController(paymentService.Object, orderService.Object, restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Owner", "invalid")
            };
            Assert.IsType<ForbidResult>(await ownerInvalidClaim.GetById(88));

            var adminController = new PaymentController(paymentService.Object, orderService.Object, restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Admin", null)
            };
            Assert.IsType<OkObjectResult>(await adminController.GetById(88));
        }

        [Fact]
        public async Task ImageController_Upload_RestrictsRestaurantsAndMenuToAdminOrOwner_AllowsCustomerProfile()
        {
            var env = new Mock<IWebHostEnvironment>();
            var controller = new ImageController(env.Object)
            {
                ControllerContext = CreateControllerContext("Customer", "500")
            };

            Assert.IsType<ForbidResult>(await controller.Upload("restaurants", null!));
            Assert.IsType<ForbidResult>(await controller.Upload("menu", null!));
            Assert.IsType<BadRequestObjectResult>(await controller.Upload("profile", null!));
        }

        [Fact]
        public async Task OrderController_GetById_UnknownRole_ReturnsForbid()
        {
            var orderService = new Mock<IOrderService>();
            var restaurantService = new Mock<IRestaurantService>();
            var deliveryService = new Mock<IOrderDeliveryService>();

            orderService.Setup(o => o.GetByIdAsync(15)).ReturnsAsync(new OrderResponseDto
            {
                Id = 15,
                UserId = 999,
                RestaurantId = 10
            });

            var controller = new OrderController(orderService.Object, restaurantService.Object, deliveryService.Object)
            {
                ControllerContext = CreateControllerContext("Support", "500")
            };

            Assert.IsType<ForbidResult>(await controller.GetByIdAsync(15));
        }

        [Fact]
        public async Task RestaurantRatingController_GetById_DifferentCustomer_ReturnsForbid()
        {
            var ratingService = new Mock<IRestaurantRatingService>();
            var restaurantService = new Mock<IRestaurantService>();

            ratingService.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(new RestaurantRatingResponseDto
            {
                Id = 7,
                RestaurantId = 10,
                UserId = 999,
                Rating = 5
            });

            var controller = new RestaurantRatingController(ratingService.Object, restaurantService.Object)
            {
                ControllerContext = CreateControllerContext("Customer", "500")
            };

            Assert.IsType<ForbidResult>(await controller.GetById(7));
        }

        [Fact]
        public async Task Controllers_InvalidOrMissingUserIdClaim_ReturnForbidResult()
        {
            var paymentController = new PaymentController(
                Mock.Of<IPaymentService>(),
                Mock.Of<IOrderService>(),
                Mock.Of<IRestaurantService>())
            {
                ControllerContext = CreateControllerContext("Customer", "not-an-int")
            };

            Assert.IsType<ForbidResult>(await paymentController.GetByUserId(1));
            Assert.IsType<ForbidResult>(await paymentController.Create(new CreatePaymentDto { OrderId = 1, PaymentMethod = "UPI" }));

            var orderController = new OrderController(
                Mock.Of<IOrderService>(),
                Mock.Of<IRestaurantService>(),
                Mock.Of<IOrderDeliveryService>())
            {
                ControllerContext = CreateControllerContext("Customer", null)
            };

            Assert.IsType<ForbidResult>(await orderController.GetByUserId(1));
            Assert.IsType<ForbidResult>(await orderController.GetOwnerOrders());
            Assert.IsType<ForbidResult>(await orderController.Create(new CreateOrderDto()));
            Assert.IsType<ForbidResult>(await orderController.Cancel(1));
            Assert.IsType<ForbidResult>(await orderController.AdminCancel(1));
            Assert.IsType<ForbidResult>(await orderController.Override(1, new AdminOverrideOrderDto { Status = "Cancelled", Reason = "Test" }));

            var savedAddressController = new SavedAddressController(Mock.Of<ISavedAddressService>())
            {
                ControllerContext = CreateControllerContext("Customer", "bad")
            };

            Assert.IsType<ForbidResult>(await savedAddressController.GetMyAddresses());
            Assert.IsType<ForbidResult>(await savedAddressController.Delete(1));
            Assert.IsType<ForbidResult>(await savedAddressController.SetDefault(1));

            var deliveryService = new Mock<IOrderDeliveryService>();
            deliveryService.Setup(s => s.GetByIdAsync(1)).ReturnsAsync(new OrderDeliveryResponseDto { Id = 1, OrderId = 2, DeliveryPartnerId = 10 });
            deliveryService.Setup(s => s.GetByOrderidAsync(2)).ReturnsAsync(new OrderDeliveryResponseDto { Id = 1, OrderId = 2, DeliveryPartnerId = 10 });

            var orderDeliveryController = new OrderDeliveryController(deliveryService.Object, Mock.Of<IOrderService>())
            {
                ControllerContext = CreateControllerContext("DeliveryPartner", null)
            };

            Assert.IsType<ForbidResult>(await orderDeliveryController.GetPartnerDeliveries());
            Assert.IsType<ForbidResult>(await orderDeliveryController.GetById(1));
            Assert.IsType<ForbidResult>(await orderDeliveryController.GetByOrderId(2));
            Assert.IsType<ForbidResult>(await orderDeliveryController.UpdateStatus(1, new UpdateDeliveryStatusDto { DeliveryStatus = "Picked Up" }));

            var dashboardController = new DashboardController(Mock.Of<IDashboardService>())
            {
                ControllerContext = CreateControllerContext("Owner", null)
            };
            Assert.IsType<ForbidResult>(await dashboardController.GetDashboard());

            var restaurantController = new RestaurantController(Mock.Of<IRestaurantService>())
            {
                ControllerContext = CreateControllerContext("Owner", "invalid")
            };
            Assert.IsType<ForbidResult>(await restaurantController.GetMine());
            Assert.IsType<ForbidResult>(await restaurantController.Create(new CreateRestaurantDto()));

            var favoriteController = new FavoriteController(Mock.Of<IFavoriteService>())
            {
                ControllerContext = CreateControllerContext("Customer", null)
            };
            Assert.IsType<ForbidResult>(await favoriteController.GetMyFavorites());
            Assert.IsType<ForbidResult>(await favoriteController.Create(new CreateFavoriteDto()));
            Assert.IsType<ForbidResult>(await favoriteController.Delete(1));

            var notificationController = new NotificationController(Mock.Of<INotificationService>())
            {
                ControllerContext = CreateControllerContext("Customer", "bad")
            };
            Assert.IsType<ForbidResult>(await notificationController.GetMyNotifications());
            Assert.IsType<ForbidResult>(await notificationController.GetUnreadCount());
            Assert.IsType<ForbidResult>(await notificationController.MarkAsRead(1));
            Assert.IsType<ForbidResult>(await notificationController.MarkAllAsRead());
            Assert.IsType<ForbidResult>(await notificationController.Delete(1));
            Assert.IsType<ForbidResult>(await notificationController.ClearAll());

            var wishlistController = new WishlistController(Mock.Of<IWishlistService>())
            {
                ControllerContext = CreateControllerContext("Customer", null)
            };
            Assert.IsType<ForbidResult>(await wishlistController.GetMyWishlist());
            Assert.IsType<ForbidResult>(await wishlistController.Create(new CreateWishlistDto()));
            Assert.IsType<ForbidResult>(await wishlistController.DeleteByMenu(1));
            Assert.IsType<ForbidResult>(await wishlistController.Clear());

            var reviewController = new ReviewController(Mock.Of<IReviewService>(), Mock.Of<IRestaurantService>())
            {
                ControllerContext = CreateControllerContext("Customer", "bad")
            };
            Assert.IsType<ForbidResult>(await reviewController.GetMyReviews());
            Assert.IsType<ForbidResult>(await reviewController.GetEligibleOrders());
            Assert.IsType<ForbidResult>(await reviewController.GetOwnerReviews());
            Assert.IsType<ForbidResult>(await reviewController.Create(new CreateReviewDto()));
            Assert.IsType<ForbidResult>(await reviewController.Update(1, new UpdateReviewDto()));
            Assert.IsType<ForbidResult>(await reviewController.Delete(1));
        }

        [Theory]
        [InlineData("Admin")]
        [InlineData("DeliveryPartner")]
        [InlineData("Delivery Partner")]
        public async Task AuthController_Register_DisallowedPublicRole_ReturnsBadRequestWithoutCallingService(string role)
        {
            var userService = new Mock<IUserService>();
            var controller = new AuthController(userService.Object);

            var result = await controller.Register(new RegisterRequestDto
            {
                Name = "Test",
                Email = "test@example.com",
                PhoneNumber = "9876543210",
                Password = "Password@123",
                Role = role
            });

            Assert.IsType<BadRequestObjectResult>(result);
            userService.Verify(s => s.RegisterAsync(It.IsAny<RegisterRequestDto>()), Times.Never);
        }
    }
}
