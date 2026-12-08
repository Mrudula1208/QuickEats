using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using QuickEats.API.Common;
using QuickEats.API.Controllers;
using QuickEats.API.Data;
using QuickEats.API.DTOs;
using QuickEats.API.DTos.Coupon;
using QuickEats.API.DTos.Favorite;
using QuickEats.API.DTos.Menu;
using QuickEats.API.DTos.Order;
using QuickEats.API.DTos.OrderDelivery;
using QuickEats.API.DTos.Payment;
using QuickEats.API.DTos.Restaurant;
using QuickEats.API.DTos.Review;
using QuickEats.API.DTos.User;
using QuickEats.API.DTos.Wishlist;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using QuickEats.API.Services.Interfaces;
using Xunit;

namespace QuickEats.API.Tests.Services
{
    public class Part5RepositoryAndServiceIntegrityTests
    {
        [Fact]
        public async Task CategoryService_GetAllAsync_UsesDatabaseGroupedCountsInsteadOfFullMenuLoad()
        {
            var catRepo = new Mock<ICategoryRepository>();
            var menuRepo = new Mock<IMenuRepository>();
            catRepo.Setup(c => c.GetAllAsync()).ReturnsAsync(new List<Category>
            {
                new Category { Id = 1, Name = "Pizza" },
                new Category { Id = 2, Name = "Biryani" }
            });
            menuRepo.Setup(m => m.GetCategoryCountsAsync()).ReturnsAsync(new Dictionary<string, int>
            {
                ["pizza"] = 4
            });

            var service = new CategoryService(catRepo.Object, menuRepo.Object);
            var result = (await service.GetAllAsync()).ToList();

            Assert.Equal(4, result.First(c => c.Name == "Pizza").MenuItemCount);
            Assert.Equal(0, result.First(c => c.Name == "Biryani").MenuItemCount);
            menuRepo.Verify(m => m.GetCategoryCountsAsync(), Times.Once);
            menuRepo.Verify(m => m.GetAllAsync(), Times.Never);
        }

        [Fact]
        public async Task CouponService_CreateAsync_DuplicateCode_ThrowsBadRequestException()
        {
            var couponRepo = new Mock<ICouponRepository>();
            couponRepo.Setup(r => r.GetByCodeAsync("SAVE20")).ReturnsAsync(new Coupon { Id = 1, Code = "SAVE20" });

            var service = new CouponService(couponRepo.Object);

            await Assert.ThrowsAsync<BadRequestException>(() =>
                service.CreateAsync(new CreateCouponDto
                {
                    CouponCode = "save20",
                    MinimumOrderAmount = 200,
                    DiscountAmount = 20,
                    ExpiryDate = DateTime.UtcNow.AddDays(5),
                    IsActive = true
                }));

            couponRepo.Verify(r => r.AddAsync(It.IsAny<Coupon>()), Times.Never);
        }

        [Fact]
        public async Task CouponService_GetActiveAsync_ExcludesInactiveAndExpiredCoupons()
        {
            var couponRepo = new Mock<ICouponRepository>();
            couponRepo.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<Coupon>
            {
                new Coupon { Id = 1, Code = "VALID10", IsActive = true, ExpiryDate = DateTime.UtcNow.AddDays(3) },
                new Coupon { Id = 2, Code = "OFF10", IsActive = false, ExpiryDate = DateTime.UtcNow.AddDays(3) },
                new Coupon { Id = 3, Code = "OLD10", IsActive = true, ExpiryDate = DateTime.UtcNow.AddDays(-1) }
            });

            var service = new CouponService(couponRepo.Object);
            var active = (await service.GetActiveAsync()).ToList();

            Assert.Single(active);
            Assert.Equal("VALID10", active[0].CouponCode);
        }

        [Fact]
        public async Task FavoriteService_PreventsDuplicates_AndUsesBatchRestaurantLookup()
        {
            var favRepo = new Mock<IFavoriteRepository>();
            var restRepo = new Mock<IRestaurantRepository>();

            restRepo.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new Restaurant { Id = 10, Name = "Spice Hub" });
            favRepo.Setup(f => f.GetByUserAndRestaurantAsync(5, 10)).ReturnsAsync(new Favorite { Id = 99, UserId = 5, RestaurantId = 10 });
            favRepo.Setup(f => f.GetByUserIdAsync(5)).ReturnsAsync(new List<Favorite>
            {
                new Favorite { Id = 99, UserId = 5, RestaurantId = 10 },
                new Favorite { Id = 100, UserId = 5, RestaurantId = 11 }
            });
            restRepo.Setup(r => r.GetByIdsAsync(It.IsAny<IEnumerable<int>>())).ReturnsAsync(new Dictionary<int, Restaurant>
            {
                [10] = new Restaurant { Id = 10, Name = "Spice Hub" },
                [11] = new Restaurant { Id = 11, Name = "Pizza Yard" }
            });

            var service = new FavoriteService(favRepo.Object, restRepo.Object);

            var dupResult = await service.CreateAsync(5, new CreateFavoriteDto { RestaurantId = 10 });
            Assert.Equal(99, dupResult.FavoriteId);
            favRepo.Verify(f => f.AddAsync(It.IsAny<Favorite>()), Times.Never);

            var list = (await service.GetByUserIdAsync(5)).ToList();
            Assert.Equal(2, list.Count);
            restRepo.Verify(r => r.GetByIdsAsync(It.IsAny<IEnumerable<int>>()), Times.Once);
        }

        [Fact]
        public async Task WishlistService_UsesBatchRestaurantLookup_AndDirectLookupOnDelete()
        {
            var wishRepo = new Mock<IWishlistRepository>();
            var menuRepo = new Mock<IMenuRepository>();
            var restRepo = new Mock<IRestaurantRepository>();

            wishRepo.Setup(w => w.GetByUserIdAsync(5)).ReturnsAsync(new List<WishlistItem>
            {
                new WishlistItem { Id = 1, UserId = 5, MenuId = 20, RestaurantId = 10, Menu = new MenuItem { Id = 20, Name = "Dosa", Price = 80 } }
            });
            restRepo.Setup(r => r.GetByIdsAsync(It.IsAny<IEnumerable<int>>())).ReturnsAsync(new Dictionary<int, Restaurant>
            {
                [10] = new Restaurant { Id = 10, Name = "Udupi" }
            });
            wishRepo.Setup(w => w.GetByUserAndMenuAsync(5, 20))
                .ReturnsAsync(new WishlistItem { Id = 1, UserId = 5, MenuId = 20, RestaurantId = 10 });

            var service = new WishlistService(wishRepo.Object, menuRepo.Object, restRepo.Object);

            var items = (await service.GetByUserIdAsync(5)).ToList();
            Assert.Single(items);
            Assert.Equal("Udupi", items[0].RestaurantName);
            restRepo.Verify(r => r.GetByIdsAsync(It.IsAny<IEnumerable<int>>()), Times.Once);

            await service.DeleteByMenuAsync(5, 20);
            wishRepo.Verify(w => w.GetByUserAndMenuAsync(5, 20), Times.Once);
            wishRepo.Verify(w => w.SaveChangesAsync(), Times.Once);
        }

        [Fact]
        public async Task ReviewService_CreateAsync_RejectsDuplicateReviewForSameRestaurant()
        {
            var reviewRepo = new Mock<IReviewRepository>();
            var orderRepo = new Mock<IOrderRepository>();

            orderRepo.Setup(o => o.GetByUserIdAsync(5)).ReturnsAsync(new List<Order>
            {
                new Order { Id = 1, UserId = 5, RestaurantId = 10, Status = "Delivered" }
            });
            reviewRepo.Setup(r => r.GetByCustomerIdAsync(5)).ReturnsAsync(new List<Reviews>
            {
                new Reviews { Id = 8, CustomerId = 5, RestaurantId = 10, Rating = 5, Comment = "First" }
            });

            var service = new ReviewService(reviewRepo.Object, orderRepo.Object);

            await Assert.ThrowsAsync<BadRequestException>(() =>
                service.CreateAsync(5, new CreateReviewDto { RestaurantId = 10, Rating = 4, Comment = "Second" }));

            reviewRepo.Verify(r => r.AddAsync(It.IsAny<Reviews>()), Times.Never);
        }

        [Fact]
        public async Task MenuService_GetTrendingAsync_UsesBatchRatingsInsteadOfPerItemQuery()
        {
            var menuRepo = new Mock<IMenuRepository>();
            var reviewService = new Mock<IReviewService>();

            menuRepo.Setup(m => m.GetTrendingAsync(4)).ReturnsAsync(new List<MenuItem>
            {
                new MenuItem
                {
                    Id = 1,
                    Name = "Biryani",
                    Price = 250,
                    IsAvailable = true,
                    RestaurantId = 10,
                    Restaurant = new Restaurant { Id = 10, Name = "Spice" },
                    TotalOrdered = 12
                },
                new MenuItem
                {
                    Id = 2,
                    Name = "Paneer",
                    Price = 180,
                    IsAvailable = true,
                    RestaurantId = 20,
                    Restaurant = new Restaurant { Id = 20, Name = "Green" },
                    TotalOrdered = 8
                }
            });

            reviewService.Setup(r => r.GetAverageRatingsAsync(It.IsAny<IEnumerable<int>>()))
                .ReturnsAsync(new Dictionary<int, double>
                {
                    [10] = 4.6,
                    [20] = 4.2
                });

            var service = new MenuService(menuRepo.Object, reviewService.Object);
            var trending = (await service.GetTrendingAsync(4)).ToList();

            Assert.Equal(2, trending.Count);
            Assert.Equal(4.6, trending[0].Rating);
            Assert.Equal(4.2, trending[1].Rating);
            reviewService.Verify(r => r.GetAverageRatingsAsync(It.Is<IEnumerable<int>>(ids => ids.Count() == 2)), Times.Once);
            reviewService.Verify(r => r.GetAverageRatingAsync(It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public async Task MenuService_GetCategoriesAsync_UsesDistinctQueryInsteadOfLoadingAllItems()
        {
            var menuRepo = new Mock<IMenuRepository>();
            var reviewService = new Mock<IReviewService>();
            menuRepo.Setup(m => m.GetDistinctCategoriesAsync())
                .ReturnsAsync(new List<string> { "Biryani", "Pizza" });

            var service = new MenuService(menuRepo.Object, reviewService.Object);
            var categories = (await service.GetCategoriesAsync()).ToList();

            Assert.Equal(new[] { "Biryani", "Pizza" }, categories);
            menuRepo.Verify(m => m.GetDistinctCategoriesAsync(), Times.Once);
            menuRepo.Verify(m => m.GetAllAsync(), Times.Never);
        }

        [Fact]
        public async Task UserService_ProfileImageUrl_NormalizesNullToEmpty_AndSupportsPaging()
        {
            var user = new User { Id = 7, Name = "Asha", Email = "a@b.com", Role = "Customer" };
            Assert.Equal(string.Empty, user.ProfileImageUrl);

            var userRepo = new Mock<IUserRepository>();
            var jwtService = new Mock<IJwtService>();
            var deliveryRepo = new Mock<IOrderDeliveryRepository>();

            userRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(user);
            userRepo.Setup(r => r.GetPagedAsync(2, 10, "name", false, null, null, null)).ReturnsAsync(new PagedResult<User>
            {
                Items = new List<User> { user },
                TotalCount = 11,
                Page = 2,
                PageSize = 10
            });

            var service = new UserService(userRepo.Object, jwtService.Object, deliveryRepo.Object);
            await service.UpdateProfileImageUrlAsync(7, null!);

            Assert.Equal(string.Empty, user.ProfileImageUrl);
            userRepo.Verify(r => r.SaveChangesAsync(), Times.Once);

            var paged = await service.GetPagedAsync(2, 10, "name", false);
            Assert.Single(paged.Items);
            Assert.Equal(11, paged.TotalCount);
            Assert.Equal(2, paged.Page);
            Assert.Equal(10, paged.PageSize);
        }

        [Fact]
        public async Task PagedControllerEndpoints_DelegateToPagedServices()
        {
            var orderService = new Mock<IOrderService>();
            var restaurantService = new Mock<IRestaurantService>();
            var deliveryService = new Mock<IOrderDeliveryService>();
            var menuService = new Mock<IMenuService>();
            var userService = new Mock<IUserService>();

            orderService.Setup(s => s.GetPagedAsync(1, 20, null, true, null, null))
                .ReturnsAsync(new PagedResult<OrderResponseDto> { Page = 1, PageSize = 20, TotalCount = 1 });
            restaurantService.Setup(s => s.GetPagedAsync(1, 20, null, true))
                .ReturnsAsync(new PagedResult<RestaurantResponseDto> { Page = 1, PageSize = 20, TotalCount = 1 });
            menuService.Setup(s => s.GetPagedAsync(1, 20, null, true))
                .ReturnsAsync(new PagedResult<MenuResponseDto> { Page = 1, PageSize = 20, TotalCount = 1 });
            userService.Setup(s => s.GetPagedAsync(1, 20, null, true, null, null, null))
                .ReturnsAsync(new PagedResult<UserResponseDto> { Page = 1, PageSize = 20, TotalCount = 1 });

            var orderCtrl = new OrderController(orderService.Object, restaurantService.Object, deliveryService.Object);
            var restCtrl = new RestaurantController(restaurantService.Object);
            var menuCtrl = new MenuController(menuService.Object, restaurantService.Object);
            var userCtrl = new UserController(userService.Object);

            Assert.IsType<OkObjectResult>(await orderCtrl.GetPaged());
            Assert.IsType<OkObjectResult>(await restCtrl.GetPagedAsync());
            Assert.IsType<OkObjectResult>(await menuCtrl.GetPaged());
            Assert.IsType<OkObjectResult>(await userCtrl.GetPaged());

            orderService.Verify(s => s.GetPagedAsync(1, 20, null, true, null, null), Times.Once);
            restaurantService.Verify(s => s.GetPagedAsync(1, 20, null, true), Times.Once);
            menuService.Verify(s => s.GetPagedAsync(1, 20, null, true), Times.Once);
            userService.Verify(s => s.GetPagedAsync(1, 20, null, true, null, null, null), Times.Once);
        }

        [Fact]
        public async Task ReviewService_GetPublicAsync_UsesBoundedPublicQueryInsteadOfGetAll()
        {
            var reviewRepo = new Mock<IReviewRepository>();
            var orderRepo = new Mock<IOrderRepository>();

            reviewRepo.Setup(r => r.GetPublicAsync(6)).ReturnsAsync(new List<Reviews>
            {
                new Reviews
                {
                    Id = 1,
                    CustomerId = 5,
                    RestaurantId = 10,
                    Rating = 5,
                    Comment = "Great food!",
                    Customer = new User { Id = 5, Name = "Customer" },
                    Restaurant = new Restaurant { Id = 10, Name = "Spice" }
                }
            });

            var service = new ReviewService(reviewRepo.Object, orderRepo.Object);
            var reviews = (await service.GetPublicAsync(6)).ToList();

            Assert.Single(reviews);
            reviewRepo.Verify(r => r.GetPublicAsync(6), Times.Once);
            reviewRepo.Verify(r => r.GetAllAsync(), Times.Never);
        }

        [Fact]
        public void AppDbContext_ModelMetadata_HasAllUniqueIndexesBoundedColumnsAndSafeForeignKeys()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer("Server=localhost;Database=QuickEats_ModelMetadataTest;Trusted_Connection=True;")
                .Options;

            using var context = new AppDbContext(options);
            var model = context.Model;

            var userEntity = model.FindEntityType(typeof(User))!;
            Assert.Equal(256, userEntity.FindProperty(nameof(User.Email))!.GetMaxLength());
            Assert.False(userEntity.FindProperty(nameof(User.ProfileImageUrl))!.IsNullable);
            Assert.Contains(userEntity.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(User.Email) }));

            var couponEntity = model.FindEntityType(typeof(Coupon))!;
            Assert.Equal(64, couponEntity.FindProperty(nameof(Coupon.Code))!.GetMaxLength());
            Assert.Contains(couponEntity.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(Coupon.Code) }));

            var categoryEntity = model.FindEntityType(typeof(Category))!;
            Assert.Equal(100, categoryEntity.FindProperty(nameof(Category.Name))!.GetMaxLength());
            Assert.Contains(categoryEntity.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(Category.Name) }));

            var favoriteEntity = model.FindEntityType(typeof(Favorite))!;
            Assert.Contains(favoriteEntity.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(Favorite.UserId), nameof(Favorite.RestaurantId) }));
            Assert.Equal(DeleteBehavior.Cascade, favoriteEntity.GetForeignKeys().Single(fk => fk.Properties.Any(p => p.Name == nameof(Favorite.UserId))).DeleteBehavior);
            Assert.Equal(DeleteBehavior.NoAction, favoriteEntity.GetForeignKeys().Single(fk => fk.Properties.Any(p => p.Name == nameof(Favorite.RestaurantId))).DeleteBehavior);

            var wishlistEntity = model.FindEntityType(typeof(WishlistItem))!;
            Assert.Contains(wishlistEntity.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(WishlistItem.UserId), nameof(WishlistItem.MenuId) }));
            Assert.Equal(DeleteBehavior.Cascade, wishlistEntity.GetForeignKeys().Single(fk => fk.Properties.Any(p => p.Name == nameof(WishlistItem.UserId))).DeleteBehavior);
            Assert.Equal(DeleteBehavior.Cascade, wishlistEntity.GetForeignKeys().Single(fk => fk.Properties.Any(p => p.Name == nameof(WishlistItem.MenuId))).DeleteBehavior);
            Assert.Equal(DeleteBehavior.NoAction, wishlistEntity.GetForeignKeys().Single(fk => fk.Properties.Any(p => p.Name == nameof(WishlistItem.RestaurantId))).DeleteBehavior);

            var reviewEntity = model.FindEntityType(typeof(Reviews))!;
            Assert.Contains(reviewEntity.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(Reviews.CustomerId), nameof(Reviews.RestaurantId) }));

            var deliveryEntity = model.FindEntityType(typeof(OrderDelivery))!;
            Assert.Contains(deliveryEntity.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(OrderDelivery.OrderId) }));

            var paymentEntity = model.FindEntityType(typeof(Payment))!;
            Assert.Equal(32, paymentEntity.FindProperty(nameof(Payment.PaymentStatus))!.GetMaxLength());
            Assert.Contains(paymentEntity.GetIndexes(), i =>
                i.IsUnique &&
                i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(Payment.OrderId) }) &&
                i.GetFilter() == "[PaymentStatus] <> 'Failed'");

            var savedAddressEntity = model.FindEntityType(typeof(SavedAddress))!;
            Assert.Equal(DeleteBehavior.Cascade, savedAddressEntity.GetForeignKeys().Single(fk => fk.Properties.Any(p => p.Name == nameof(SavedAddress.UserId))).DeleteBehavior);

            var notificationEntity = model.FindEntityType(typeof(Notification))!;
            Assert.Equal(DeleteBehavior.Cascade, notificationEntity.GetForeignKeys().Single(fk => fk.Properties.Any(p => p.Name == nameof(Notification.UserId))).DeleteBehavior);

            var orderEntity = model.FindEntityType(typeof(Order))!;
            Assert.Null(orderEntity.FindProperty("MenuItemId"));
            var menuEntity = model.FindEntityType(typeof(MenuItem))!;
            Assert.DoesNotContain(menuEntity.GetNavigations(), n => n.Name == "Orders");
        }

        [Fact]
        public async Task UserAndOrderServices_GetPagedAndSummary_ForwardFiltersAndPreserveTotals()
        {
            var userRepo = new Mock<IUserRepository>();
            var jwtService = new Mock<IJwtService>();
            var deliveryRepo = new Mock<IOrderDeliveryRepository>();

            userRepo.Setup(r => r.GetPagedAsync(2, 10, "name", false, "ali", "Owner", true))
                .ReturnsAsync(new PagedResult<User>
                {
                    Items = new List<User> { new User { Id = 4, Name = "Ali", Email = "ali@kitchen.com", Role = "Owner", IsActive = true } },
                    TotalCount = 21,
                    Page = 2,
                    PageSize = 10
                });
            userRepo.Setup(r => r.GetSummaryAsync())
                .ReturnsAsync(new UserSummaryDto { Total = 25, Customers = 18, Owners = 5, Admins = 2 });

            var userService = new UserService(userRepo.Object, jwtService.Object, deliveryRepo.Object);
            var pagedUsers = await userService.GetPagedAsync(2, 10, "name", false, "ali", "Owner", true);
            var userSummary = await userService.GetSummaryAsync();

            Assert.Single(pagedUsers.Items);
            Assert.Equal(21, pagedUsers.TotalCount);
            Assert.Equal(3, pagedUsers.TotalPages);
            Assert.Equal(25, userSummary.Total);
            Assert.Equal(5, userSummary.Owners);

            var orderRepo = new Mock<IOrderRepository>();
            var menuRepo = new Mock<IMenuRepository>();
            var restRepo = new Mock<IRestaurantRepository>();
            var paymentService = new Mock<IPaymentService>();
            var notificationService = new Mock<INotificationService>();
            var couponRepo = new Mock<ICouponRepository>();

            orderRepo.Setup(r => r.GetPagedAsync(1, 10, "totalAmount", true, "101", "Ready for Pickup"))
                .ReturnsAsync(new PagedResult<Order>
                {
                    Items = new List<Order> { new Order { Id = 101, Status = "Ready for Pickup", TotalAmount = 420m } },
                    TotalCount = 1,
                    Page = 1,
                    PageSize = 10
                });
            orderRepo.Setup(r => r.GetSummaryAsync())
                .ReturnsAsync(new OrderSummaryDto { Total = 40, Pending = 6, Delivered = 30, Revenue = 18500m });

            var orderService = new OrderService(
                orderRepo.Object,
                menuRepo.Object,
                restRepo.Object,
                paymentService.Object,
                notificationService.Object,
                couponRepo.Object);

            var pagedOrders = await orderService.GetPagedAsync(1, 10, "totalAmount", true, "101", "Ready for Pickup");
            var orderSummary = await orderService.GetSummaryAsync();

            Assert.Single(pagedOrders.Items);
            Assert.Equal(1, pagedOrders.TotalCount);
            Assert.Equal(1, pagedOrders.TotalPages);
            Assert.Equal(40, orderSummary.Total);
            Assert.Equal(18500m, orderSummary.Revenue);
        }

        [Fact]
        public async Task AdminControllers_RemainingPagedAndSummaryEndpoints_DelegateCleanly()
        {
            var deliveryService = new Mock<IOrderDeliveryService>();
            var orderService = new Mock<IOrderService>();
            var restaurantService = new Mock<IRestaurantService>();
            var paymentService = new Mock<IPaymentService>();
            var reviewService = new Mock<IReviewService>();
            var userService = new Mock<IUserService>();

            deliveryService.Setup(s => s.GetPagedAsync(1, 20, null, true, "raj", "Assigned"))
                .ReturnsAsync(new PagedResult<OrderDeliveryResponseDto> { Page = 1, PageSize = 20, TotalCount = 1 });
            paymentService.Setup(s => s.GetPagedAsync(1, 20, "amount", true, "101", "Pending", "UPI"))
                .ReturnsAsync(new PagedResult<PaymentResponseDto> { Page = 1, PageSize = 20, TotalCount = 1 });
            reviewService.Setup(s => s.GetPagedAsync(1, 20, "rating", false, "spice", 5))
                .ReturnsAsync(new PagedResult<ReviewResponseDto> { Page = 1, PageSize = 20, TotalCount = 1 });
            userService.Setup(s => s.GetSummaryAsync())
                .ReturnsAsync(new UserSummaryDto { Total = 10 });
            orderService.Setup(s => s.GetSummaryAsync())
                .ReturnsAsync(new OrderSummaryDto { Total = 12 });

            var deliveryCtrl = new OrderDeliveryController(deliveryService.Object, orderService.Object);
            var paymentCtrl = new PaymentController(paymentService.Object, orderService.Object, restaurantService.Object);
            var reviewCtrl = new ReviewController(reviewService.Object, restaurantService.Object);
            var userCtrl = new UserController(userService.Object);
            var orderCtrl = new OrderController(orderService.Object, restaurantService.Object, deliveryService.Object);

            Assert.IsType<OkObjectResult>(await deliveryCtrl.GetPaged(1, 20, null, true, "raj", "Assigned"));
            Assert.IsType<OkObjectResult>(await paymentCtrl.GetPaged(1, 20, "amount", true, "101", "Pending", "UPI"));
            Assert.IsType<OkObjectResult>(await reviewCtrl.GetPaged(1, 20, "rating", false, "spice", 5));
            Assert.IsType<OkObjectResult>(await userCtrl.GetSummary());
            Assert.IsType<OkObjectResult>(await orderCtrl.GetSummary());
        }

        [Fact]
        public async Task DeliverySummaryAndDashboardOverview_EndpointsAndServices_DelegateCleanly()
        {
            var deliveryRepo = new Mock<IOrderDeliveryRepository>();
            var orderRepo = new Mock<IOrderRepository>();
            var userRepo = new Mock<IUserRepository>();
            var paymentService = new Mock<IPaymentService>();
            var notificationService = new Mock<INotificationService>();
            var orderService = new Mock<IOrderService>();
            var dashboardRepo = new Mock<IDashboardRepository>();

            deliveryRepo.Setup(r => r.GetSummaryAsync())
                .ReturnsAsync(new OrderDeliverySummaryDto { Total = 18, Active = 6, Completed = 12 });

            dashboardRepo.Setup(r => r.GetAdminOverviewAsync())
                .ReturnsAsync(new AdminDashboardOverviewDto
                {
                    TotalRestaurants = 5,
                    TotalMenus = 32,
                    TotalOrders = 40,
                    TotalUsers = 25,
                    TotalRevenue = 22000m,
                    TotalCustomers = 18,
                    TotalOwners = 5,
                    TotalDeliveryPartners = 2
                });

            var deliveryService = new OrderDeliveryService(
                deliveryRepo.Object,
                orderRepo.Object,
                userRepo.Object,
                paymentService.Object,
                notificationService.Object);
            var dashboardService = new DashboardService(dashboardRepo.Object);

            var delCtrl = new OrderDeliveryController(deliveryService, orderService.Object);
            var dashCtrl = new DashboardController(dashboardService);

            var delOk = Assert.IsType<OkObjectResult>(await delCtrl.GetSummary());
            var delSum = Assert.IsType<OrderDeliverySummaryDto>(delOk.Value);
            Assert.Equal(18, delSum.Total);
            Assert.Equal(6, delSum.Active);
            Assert.Equal(12, delSum.Completed);

            var dashOk = Assert.IsType<OkObjectResult>(await dashCtrl.GetAdminOverview());
            var overview = Assert.IsType<AdminDashboardOverviewDto>(dashOk.Value);
            Assert.Equal(40, overview.TotalOrders);
            Assert.Equal(22000m, overview.TotalRevenue);
        }

        [Fact]
        public async Task PaymentAndReviewSummary_EndpointsAndServices_DelegateCleanly()
        {
            var paymentRepo = new Mock<IPaymentRepository>();
            var orderRepo = new Mock<IOrderRepository>();
            var orderService = new Mock<IOrderService>();
            var restaurantService = new Mock<IRestaurantService>();
            var reviewRepo = new Mock<IReviewRepository>();

            paymentRepo.Setup(r => r.GetSummaryAsync())
                .ReturnsAsync(new PaymentSummaryDto
                {
                    TotalCount = 24,
                    TotalAmount = 14200m,
                    SuccessfulCount = 19,
                    PendingCount = 3,
                    FailedCount = 2
                });

            reviewRepo.Setup(r => r.GetSummaryAsync())
                .ReturnsAsync(new ReviewSummaryDto
                {
                    TotalReviews = 15,
                    AverageRating = 4.6,
                    ActiveRestaurantsCount = 5
                });

            var paymentService = new PaymentService(paymentRepo.Object, orderRepo.Object);
            var reviewService = new ReviewService(reviewRepo.Object, orderRepo.Object);

            var payCtrl = new PaymentController(paymentService, orderService.Object, restaurantService.Object);
            var revCtrl = new ReviewController(reviewService, restaurantService.Object);

            var payOk = Assert.IsType<OkObjectResult>(await payCtrl.GetSummary());
            var paySum = Assert.IsType<PaymentSummaryDto>(payOk.Value);
            Assert.Equal(24, paySum.TotalCount);
            Assert.Equal(14200m, paySum.TotalAmount);

            var revOk = Assert.IsType<OkObjectResult>(await revCtrl.GetSummary());
            var revSum = Assert.IsType<ReviewSummaryDto>(revOk.Value);
            Assert.Equal(15, revSum.TotalReviews);
            Assert.Equal(4.6, revSum.AverageRating);
        }
    }
}
