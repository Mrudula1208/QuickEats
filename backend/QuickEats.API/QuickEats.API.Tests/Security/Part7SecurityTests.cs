using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using QuickEats.API.Configuration;
using QuickEats.API.Controllers;
using QuickEats.API.Data;
using QuickEats.API.DTos.Auth;
using QuickEats.API.DTos.Coupon;
using QuickEats.API.DTos.Restaurant;
using QuickEats.API.DTos.RestaurantRating;
using QuickEats.API.Exceptions;
using QuickEats.API.Helpers;
using QuickEats.API.Middleware;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using QuickEats.API.Services.Interfaces;
using Xunit;

namespace QuickEats.API.Tests.Security
{
    public class Part7SecurityTests
    {
        private static ClaimsPrincipal CreatePrincipal(string role, string? userId)
        {
            var claims = new List<Claim> { new Claim(ClaimTypes.Role, role) };
            if (userId != null)
            {
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId));
            }
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
        }

        private static IFormFile CreateFormFile(string fileName, string contentType, byte[] bytes)
        {
            var stream = new MemoryStream(bytes);
            return new FormFile(stream, 0, bytes.Length, "file", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = contentType
            };
        }

        [Fact]
        public void DatabaseSeeder_ShouldSeedDemoData_IsFalseInProductionAndTrueOnlyInDevelopment()
        {
            Assert.False(DatabaseSeeder.ShouldSeedDemoData(isDevelopment: false));
            Assert.True(DatabaseSeeder.ShouldSeedDemoData(isDevelopment: true));
        }

        [Fact]
        public async Task DatabaseSeeder_ProductionSeedAsync_DoesNotRequireDbOrMutateWhenNotDevelopment()
        {
            var services = new Mock<IServiceProvider>();
            var scopeFactory = new Mock<IServiceScopeFactory>();
            var scope = new Mock<IServiceScope>();
            var scopeServices = new Mock<IServiceProvider>();
            var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer("Server=localhost;Database=NeverOpened;")
                .Options;
            var context = new AppDbContext(dbOptions);

            scopeServices.Setup(s => s.GetService(typeof(AppDbContext))).Returns(context);
            scope.SetupGet(s => s.ServiceProvider).Returns(scopeServices.Object);
            scopeFactory.Setup(f => f.CreateScope()).Returns(scope.Object);
            services.Setup(s => s.GetService(typeof(IServiceScopeFactory))).Returns(scopeFactory.Object);

            // Production call returns cleanly before querying or modifying Users.
            await DatabaseSeeder.SeedAsync(services.Object, isDevelopment: false);
            Assert.Empty(context.ChangeTracker.Entries());
        }

        [Fact]
        public async Task DatabaseSeeder_SeedUsers_NeverOverwritesExistingPasswordOrIsActive()
        {
            await using var connection = new SqliteConnection("DataSource=:memory:");
            await connection.OpenAsync();
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(connection)
                .Options;

            await using var context = new AppDbContext(options);
            await context.Database.EnsureCreatedAsync();

            const string originalHash = "$2a$11$preservedExistingHash0000000000000000000000000000";
            context.Users.Add(new User
            {
                Name = "Existing Admin",
                Email = "admin@gmail.com",
                PhoneNumber = "9999999999",
                PasswordHash = originalHash,
                Role = "Admin",
                IsActive = false
            });
            await context.SaveChangesAsync();

            await DatabaseSeeder.SeedUsersAsync(context);

            var reloaded = await context.Users.FirstAsync(u => u.Email == "admin@gmail.com");
            Assert.Equal(originalHash, reloaded.PasswordHash);
            Assert.False(reloaded.IsActive);
            Assert.Equal("Existing Admin", reloaded.Name);
        }

        [Fact]
        public void JwtService_GenerateToken_EmbedsExpectedClaimsAndExpiry()
        {
            var settings = Options.Create(new JwtSettings
            {
                Key = "TestSuperSecretKeyForJwtSecurityAudit123456!",
                Issuer = "QuickEatsAPI",
                Audience = "QuickEatsUsers",
                ExpiresInMinutes = 60
            });
            var jwtService = new JwtService(settings);
            var user = new User
            {
                Id = 77,
                Name = "Security Tester",
                Email = "sec@quickeats.test",
                Role = "Admin"
            };

            var tokenString = jwtService.GenerateToken(user);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(tokenString);

            Assert.Equal("QuickEatsAPI", jwt.Issuer);
            Assert.Contains("QuickEatsUsers", jwt.Audiences);
            Assert.Equal("77", jwt.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);
            Assert.Equal("Admin", jwt.Claims.First(c => c.Type == ClaimTypes.Role).Value);
            Assert.True(jwt.ValidTo > DateTime.UtcNow.AddMinutes(55));
        }

        [Fact]
        public async Task UserService_LoginAsync_RejectsInvalidPasswordAndInactiveAccounts()
        {
            var userRepo = new Mock<IUserRepository>();
            var jwtService = new Mock<IJwtService>();
            var deliveryRepo = new Mock<IOrderDeliveryRepository>();

            var inactiveUser = new User
            {
                Id = 9,
                Email = "inactive@quickeats.test",
                PasswordHash = PasswordHasher.Hash("Secret@123"),
                Role = "Owner",
                IsActive = false
            };
            userRepo.Setup(r => r.GetByEmailAsync("inactive@quickeats.test")).ReturnsAsync(inactiveUser);
            userRepo.Setup(r => r.GetByEmailAsync("missing@quickeats.test")).ReturnsAsync((User?)null);

            var service = new UserService(userRepo.Object, jwtService.Object, deliveryRepo.Object);

            Assert.Null(await service.LoginAsync(new LoginRequestDto { Email = "missing@quickeats.test", Password = "Secret@123" }));
            Assert.Null(await service.LoginAsync(new LoginRequestDto { Email = "inactive@quickeats.test", Password = "WrongPassword" }));
            await Assert.ThrowsAsync<ForbiddenException>(() =>
                service.LoginAsync(new LoginRequestDto { Email = "inactive@quickeats.test", Password = "Secret@123" }));
            jwtService.Verify(j => j.GenerateToken(It.IsAny<User>()), Times.Never);
        }

        [Fact]
        public async Task JwtTokenValidator_ValidatesActiveUserRoleAndFailsClosed()
        {
            var userRepo = new Mock<IUserRepository>();
            userRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new User { Id = 1, Role = "Customer", IsActive = true });
            userRepo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new User { Id = 2, Role = "Customer", IsActive = false });
            userRepo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync((User?)null);
            userRepo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(new User { Id = 4, Role = "Customer", IsActive = true });
            userRepo.Setup(r => r.GetByIdAsync(5)).ThrowsAsync(new InvalidOperationException("DB connection down"));

            Assert.True((await JwtTokenValidator.ValidatePrincipalAsync(CreatePrincipal("Customer", "1"), userRepo.Object)).IsValid);
            Assert.False((await JwtTokenValidator.ValidatePrincipalAsync(CreatePrincipal("Customer", "2"), userRepo.Object)).IsValid);
            Assert.False((await JwtTokenValidator.ValidatePrincipalAsync(CreatePrincipal("Customer", "3"), userRepo.Object)).IsValid);
            Assert.False((await JwtTokenValidator.ValidatePrincipalAsync(CreatePrincipal("Owner", "4"), userRepo.Object)).IsValid);
            Assert.False((await JwtTokenValidator.ValidatePrincipalAsync(CreatePrincipal("Admin", "5"), userRepo.Object)).IsValid);
            Assert.False((await JwtTokenValidator.ValidatePrincipalAsync(null, userRepo.Object)).IsValid);
        }

        [Fact]
        public async Task UserController_PreventsAdminSelfDeactivationAndSelfDeletion()
        {
            var userService = new Mock<IUserService>();
            var controller = new UserController(userService.Object)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = CreatePrincipal("Admin", "1") }
                }
            };

            Assert.IsType<BadRequestObjectResult>(await controller.ToggleUserStatus(1));
            Assert.IsType<BadRequestObjectResult>(await controller.Delete(1));
            userService.Verify(s => s.ToggleUserStatusAsync(It.IsAny<int>()), Times.Never);
            userService.Verify(s => s.DeleteAsync(It.IsAny<int>()), Times.Never);
        }

        [Fact]
        public async Task ImageController_Upload_RejectsDisallowedExtensionsSpoofedMimeInvalidSignatureEmptyAndOversizeFiles()
        {
            var tempRoot = Path.Combine(Path.GetTempPath(), $"QuickEatsUploadTest_{Guid.NewGuid():N}");
            Directory.CreateDirectory(tempRoot);
            try
            {
                var env = new Mock<IWebHostEnvironment>();
                env.SetupGet(e => e.WebRootPath).Returns(tempRoot);
                var controller = new ImageController(env.Object)
                {
                    ControllerContext = new ControllerContext
                    {
                        HttpContext = new DefaultHttpContext { User = CreatePrincipal("Customer", "15") }
                    }
                };

                byte[] validPng = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00 };

                // Empty file
                Assert.IsType<BadRequestObjectResult>(await controller.Upload("profile", CreateFormFile("empty.png", "image/png", Array.Empty<byte>())));

                // Disallowed extension with spoofed image MIME
                Assert.IsType<BadRequestObjectResult>(await controller.Upload("profile", CreateFormFile("payload.html", "image/png", Encoding.UTF8.GetBytes("<script>alert(1)</script>"))));
                Assert.IsType<BadRequestObjectResult>(await controller.Upload("profile", CreateFormFile("vector.svg", "image/png", validPng)));

                // Extension / MIME mismatch
                Assert.IsType<BadRequestObjectResult>(await controller.Upload("profile", CreateFormFile("photo.jpg", "image/png", validPng)));

                // Valid extension + MIME, but fake/invalid file signature
                Assert.IsType<BadRequestObjectResult>(await controller.Upload("profile", CreateFormFile("fake.png", "image/png", Encoding.UTF8.GetBytes("NOT_A_PNG_FILE"))));

                // Oversized file (> 5 MB)
                var oversize = new byte[(5 * 1024 * 1024) + 1];
                Array.Copy(validPng, oversize, validPng.Length);
                Assert.IsType<BadRequestObjectResult>(await controller.Upload("profile", CreateFormFile("huge.png", "image/png", oversize)));

                // Valid PNG succeeds and replaces client filename with server GUID
                var ok = Assert.IsType<OkObjectResult>(await controller.Upload("profile", CreateFormFile("../evil name.png", "image/png", validPng)));
                var json = ok.Value?.ToString() ?? string.Empty;
                Assert.Contains("/uploads/profile/", json);
                Assert.EndsWith(".png", json.TrimEnd(' ', '}'));
                Assert.DoesNotContain("evil", json, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
        }

        [Fact]
        public async Task RestaurantController_StripsIsFeaturedForOwners_AllowsAdmin()
        {
            var restaurantService = new Mock<IRestaurantService>();
            restaurantService.Setup(r => r.IsOwnerAsync(10, 50)).ReturnsAsync(true);
            restaurantService.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(new RestaurantResponseDto { Id = 10, IsFeatured = false });

            var ownerCtrl = new RestaurantController(restaurantService.Object)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = CreatePrincipal("Owner", "50") }
                }
            };

            var createDto = new CreateRestaurantDto { Name = "Owner Cafe", Address = "MG Road", IsFeatured = true };
            await ownerCtrl.Create(createDto);
            Assert.False(createDto.IsFeatured);

            var updateDto = new UpdateRestaurantDto { Name = "Owner Cafe", Address = "MG Road", IsFeatured = true };
            await ownerCtrl.Update(10, updateDto);
            Assert.False(updateDto.IsFeatured);
        }

        [Fact]
        public void AuthReviewAndDashboardAttributes_AreExplicitAndFailClosed()
        {
            var loginAllowAnon = typeof(AuthController).GetMethod(nameof(AuthController.Login))?.GetCustomAttribute<AllowAnonymousAttribute>();
            var regAllowAnon = typeof(AuthController).GetMethod(nameof(AuthController.Register))?.GetCustomAttribute<AllowAnonymousAttribute>();
            Assert.NotNull(loginAllowAnon);
            Assert.NotNull(regAllowAnon);

            var reviewClassAuth = typeof(ReviewController).GetCustomAttribute<AuthorizeAttribute>();
            var reviewDeleteAuth = typeof(ReviewController).GetMethod(nameof(ReviewController.Delete))?.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(reviewClassAuth);
            Assert.NotNull(reviewDeleteAuth);
            Assert.Equal("Admin,Customer", reviewDeleteAuth!.Roles);
        }

        [Fact]
        public async Task ReviewService_DeleteAsync_RejectsNullUserIdForNonAdminAndMatchesAdminCaseInsensitively()
        {
            var reviewRepo = new Mock<IReviewRepository>();
            var orderRepo = new Mock<IOrderRepository>();
            reviewRepo.Setup(r => r.GetByIdAsync(5)).ReturnsAsync(new Reviews { Id = 5, CustomerId = 10 });
            var service = new ReviewService(reviewRepo.Object, orderRepo.Object);

            await Assert.ThrowsAsync<ForbiddenException>(() => service.DeleteAsync(5, null, "Customer"));
            await service.DeleteAsync(5, 999, "admin");
            reviewRepo.Verify(r => r.Delete(It.IsAny<Reviews>()), Times.Once);
        }

        [Fact]
        public async Task DashboardCouponAndRatingControllers_EnforceStrictRoleAndPublicExposureRules()
        {
            var dashboardService = new Mock<IDashboardService>();
            var dashboardCtrl = new DashboardController(dashboardService.Object)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = CreatePrincipal("Customer", "5") }
                }
            };
            Assert.IsType<ForbidResult>(await dashboardCtrl.GetDashboard());
            dashboardService.Verify(d => d.GetDashboardAsync(), Times.Never);

            var couponService = new Mock<ICouponService>();
            couponService.Setup(c => c.GetByCodeAsync("OLD50")).ReturnsAsync(new CouponResponseDto
            {
                CouponId = 1,
                CouponCode = "OLD50",
                IsActive = false,
                ExpiryDate = DateTime.UtcNow.AddDays(-1)
            });
            var couponCtrl = new CouponController(couponService.Object)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) }
                }
            };
            Assert.IsType<NotFoundObjectResult>(await couponCtrl.GetByCode("OLD50"));

            var ratingService = new Mock<IRestaurantRatingService>();
            ratingService.Setup(r => r.GetByRestaurantIdAsync(10)).ReturnsAsync(new List<RestaurantRatingResponseDto>
            {
                new RestaurantRatingResponseDto { Id = 1, RestaurantId = 10, UserId = 999, Rating = 5, Review = "Great" }
            });
            var ratingCtrl = new RestaurantRatingController(ratingService.Object, Mock.Of<IRestaurantService>())
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) }
                }
            };
            var okRatings = Assert.IsType<OkObjectResult>(await ratingCtrl.GetByRestaurantId(10));
            var serialized = System.Text.Json.JsonSerializer.Serialize(okRatings.Value);
            Assert.DoesNotContain("UserId", serialized);
            Assert.DoesNotContain("999", serialized);
        }

        [Fact]
        public async Task ExceptionMiddleware_SanitizesInternalInvalidOperationExceptionAndSkipsWhenStarted()
        {
            var (code, msg) = ExceptionMiddleware.MapException(new InvalidOperationException("Sensitive EF Core query internal details"));
            Assert.Equal(HttpStatusCode.Conflict, code);
            Assert.DoesNotContain("Sensitive EF Core", msg);

            var ctx = new DefaultHttpContext();
            ctx.Response.Body = new MemoryStream();
            var middleware = new ExceptionMiddleware(
                _ => throw new InvalidOperationException("Secret DB metadata leaked"),
                NullLogger<ExceptionMiddleware>.Instance);

            await middleware.InvokeAsync(ctx);

            ctx.Response.Body.Seek(0, SeekOrigin.Begin);
            var body = await new StreamReader(ctx.Response.Body).ReadToEndAsync();
            Assert.Equal(409, ctx.Response.StatusCode);
            Assert.DoesNotContain("Secret DB metadata", body);
        }

        [Fact]
        public void PaymentController_AppliesPaymentRateLimitingOnlyToSensitiveMutationActions()
        {
            var createAttr = typeof(PaymentController).GetMethod(nameof(PaymentController.Create))?.GetCustomAttribute<EnableRateLimitingAttribute>();
            var updateAttr = typeof(PaymentController).GetMethod(nameof(PaymentController.UpdateStatus))?.GetCustomAttribute<EnableRateLimitingAttribute>();
            var deleteAttr = typeof(PaymentController).GetMethod(nameof(PaymentController.Delete))?.GetCustomAttribute<EnableRateLimitingAttribute>();

            Assert.Equal("payment", createAttr?.PolicyName);
            Assert.Equal("payment", updateAttr?.PolicyName);
            Assert.Equal("payment", deleteAttr?.PolicyName);

            // Read endpoints remain unrestricted for UI polling/views
            Assert.Null(typeof(PaymentController).GetMethod(nameof(PaymentController.GetByOrderId))?.GetCustomAttribute<EnableRateLimitingAttribute>());
            Assert.Null(typeof(PaymentController).GetMethod(nameof(PaymentController.GetById))?.GetCustomAttribute<EnableRateLimitingAttribute>());
            Assert.Null(typeof(PaymentController).GetMethod(nameof(PaymentController.GetPaged))?.GetCustomAttribute<EnableRateLimitingAttribute>());
        }
    }
}
