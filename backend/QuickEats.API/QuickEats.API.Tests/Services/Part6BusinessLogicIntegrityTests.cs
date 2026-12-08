using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using QuickEats.API.Controllers;
using QuickEats.API.DTos.Menu;
using QuickEats.API.DTos.Order;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using QuickEats.API.Services.Interfaces;
using Xunit;

namespace QuickEats.API.Tests.Services
{
    public class Part6BusinessLogicIntegrityTests
    {
        [Fact]
        public void PaymentController_UpdateStatus_RequiresAdminRoleOnly()
        {
            var method = typeof(PaymentController).GetMethod(nameof(PaymentController.UpdateStatus));
            Assert.NotNull(method);
            var authorize = method!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(authorize);
            Assert.Equal("Admin", authorize!.Roles);
        }

        [Fact]
        public void RevenueOrderFilter_ExcludesCancelledAndUnpaidOnlineOrders_IncludingRefundPending()
        {
            var orders = new List<Order>
            {
                new Order { Id = 1, Status = "Confirmed", PaymentMethod = "Cash On Delivery", TotalAmount = 250m },
                new Order
                {
                    Id = 2,
                    Status = "Delivered",
                    PaymentMethod = "UPI",
                    TotalAmount = 400m,
                    Payments = new List<Payment> { new Payment { PaymentStatus = "Success" } }
                },
                new Order
                {
                    Id = 3,
                    Status = "Pending",
                    PaymentMethod = "UPI",
                    TotalAmount = 999m,
                    Payments = new List<Payment> { new Payment { PaymentStatus = "Pending" } }
                },
                new Order
                {
                    Id = 4,
                    Status = "Cancelled",
                    PaymentMethod = "UPI",
                    TotalAmount = 500m,
                    Payments = new List<Payment> { new Payment { PaymentStatus = "Refund Pending" } }
                },
                new Order
                {
                    Id = 5,
                    Status = "Cancelled",
                    PaymentMethod = "Card",
                    TotalAmount = 600m,
                    Payments = new List<Payment> { new Payment { PaymentStatus = "Success" } }
                }
            };

            var predicate = DashboardRepository.RevenueOrderFilter.Compile();
            var recognizedRevenue = orders.Where(predicate).Sum(o => o.TotalAmount);

            Assert.Equal(650m, recognizedRevenue);
        }

        [Fact]
        public async Task CustomerCancelAndOwnerReject_ReconcilePaymentsThroughOrderService()
        {
            var orderRepo = new Mock<IOrderRepository>();
            var menuRepo = new Mock<IMenuRepository>();
            var restaurantRepo = new Mock<IRestaurantRepository>();
            var paymentService = new Mock<IPaymentService>();
            var notificationService = new Mock<INotificationService>();
            var couponRepo = new Mock<ICouponRepository>();

            var customerOrder = new Order { Id = 88, UserId = 5, Status = "Confirmed", PaymentMethod = "UPI" };
            orderRepo.Setup(r => r.GetByIdAsync(88)).ReturnsAsync(customerOrder);

            var ownerOrder = new Order { Id = 89, UserId = 6, Status = "Pending", PaymentMethod = "Cash On Delivery" };
            orderRepo.Setup(r => r.GetByIdAsync(89)).ReturnsAsync(ownerOrder);

            var orderService = new OrderService(
                orderRepo.Object,
                menuRepo.Object,
                restaurantRepo.Object,
                paymentService.Object,
                notificationService.Object,
                couponRepo.Object);

            await orderService.CancelAsync(88, userId: 5);
            await orderService.UpdateStatusAsync(89, new UpdateOrderStatusDto { Status = "Cancelled" });

            paymentService.Verify(p => p.HandleOrderCancellationAsync(88, false), Times.Once);
            paymentService.Verify(p => p.HandleOrderCancellationAsync(89, false), Times.Once);
        }

        [Fact]
        public async Task MenuService_CreateAsync_MissingRestaurant_ThrowsNotFoundException()
        {
            var menuRepo = new Mock<IMenuRepository>();
            var reviewService = new Mock<IReviewService>();
            var restaurantRepo = new Mock<IRestaurantRepository>();
            restaurantRepo.Setup(r => r.GetByIdAsync(404)).ReturnsAsync((Restaurant?)null);

            var service = new MenuService(menuRepo.Object, reviewService.Object, restaurantRepo.Object);

            await Assert.ThrowsAsync<NotFoundException>(() => service.CreateAsync(new CreateMenuDto
            {
                RestaurantId = 404,
                Name = "Ghost Dish",
                Price = 120m
            }));

            menuRepo.Verify(m => m.AddAsync(It.IsAny<MenuItem>()), Times.Never);
        }

        [Fact]
        public async Task OrderController_OwnerUpdateStatus_NormalizesAliasAndCasingBeforeAllowlistCheck()
        {
            var orderService = new Mock<IOrderService>();
            var restaurantService = new Mock<IRestaurantService>();
            var deliveryService = new Mock<IOrderDeliveryService>();

            orderService.Setup(s => s.GetByIdAsync(100))
                .ReturnsAsync(new OrderResponseDto { Id = 100, RestaurantId = 7, Status = "Preparing" });
            restaurantService.Setup(r => r.IsOwnerAsync(7, 42)).ReturnsAsync(true);

            var controller = new OrderController(orderService.Object, restaurantService.Object, deliveryService.Object)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                        {
                            new Claim(ClaimTypes.Role, "Owner"),
                            new Claim(ClaimTypes.NameIdentifier, "42")
                        }, "TestAuth"))
                    }
                }
            };

            var result = await controller.UpdateStatus(100, new UpdateOrderStatusDto { Status = "ready" });

            Assert.IsType<OkObjectResult>(result);
            orderService.Verify(s => s.UpdateStatusAsync(
                100,
                It.Is<UpdateOrderStatusDto>(d => d.Status == "Ready for Pickup")),
                Times.Once);
        }
    }
}
