using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using QuickEats.API.Data;
using QuickEats.API.Helpers;
using QuickEats.API.Models;
using QuickEats.API.Services.Interfaces;
using Xunit;

namespace QuickEats.API.Tests.Integration
{
    public class ProgramWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Jwt:Key", "IntegrationTestJwtKeyWithMoreThan32Chars!");
            builder.UseSetting("Jwt:Issuer", "QuickEatsAPI");
            builder.UseSetting("Jwt:Audience", "QuickEatsUsers");
            builder.UseSetting("Jwt:ExpiresInMinutes", "60");
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=unused;Database=unused;");
            builder.UseSetting("AllowedHosts", "*");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<DbContextOptions>();

                services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
            });
        }

        public async Task InitializeAsync()
        {
            await _connection.OpenAsync();
            // Triggers host build using real Program.cs, then creates SQLite schema.
            _ = Services;
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.EnsureCreatedAsync();
        }

        public new async Task DisposeAsync()
        {
            await _connection.DisposeAsync();
            await base.DisposeAsync();
        }
    }

    public class ProgramWebApplicationFactoryTests
    {
        [Fact]
        public async Task RealProgramPipeline_AuthJwtHeadersRoleActiveCheckAndExceptionMiddleware_WorkEndToEnd()
        {
            await using var factory = new ProgramWebApplicationFactory();
            await factory.InitializeAsync();
            using var client = factory.CreateClient();

            // 1. Register a real customer via AuthController -> UserService -> UserRepository -> SQLite
            var registerPayload = new
            {
                name = "Real Customer",
                email = "real.cust@test.com",
                phoneNumber = "9876543210",
                password = "Password@123",
                role = "Customer"
            };
            var regRes = await client.PostAsJsonAsync("/api/Auth/register", registerPayload);
            Assert.Equal(HttpStatusCode.OK, regRes.StatusCode);

            // 2. Login to get a real JWT from JwtService
            var loginRes = await client.PostAsJsonAsync("/api/Auth/login", new
            {
                email = "real.cust@test.com",
                password = "Password@123"
            });
            Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

            using var loginJson = JsonDocument.Parse(await loginRes.Content.ReadAsStringAsync());
            var token = loginJson.RootElement.GetProperty("token").GetString();
            var userId = loginJson.RootElement.GetProperty("id").GetInt32();
            Assert.False(string.IsNullOrWhiteSpace(token));

            // 3. Authenticated GET /api/User/me succeeds and includes baseline security headers from Program.cs
            using (var meReq = new HttpRequestMessage(HttpMethod.Get, "/api/User/me"))
            {
                meReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var meRes = await client.SendAsync(meReq);
                Assert.Equal(HttpStatusCode.OK, meRes.StatusCode);
                Assert.Equal("nosniff", meRes.Headers.GetValues("X-Content-Type-Options").Single());
                Assert.Equal("DENY", meRes.Headers.GetValues("X-Frame-Options").Single());
                Assert.Equal("strict-origin-when-cross-origin", meRes.Headers.GetValues("Referrer-Policy").Single());
            }

            // 4. Customer calling Admin-only GET /api/User returns 403 Forbidden
            using (var adminReq = new HttpRequestMessage(HttpMethod.Get, "/api/User"))
            {
                adminReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var adminRes = await client.SendAsync(adminReq);
                Assert.Equal(HttpStatusCode.Forbidden, adminRes.StatusCode);
            }

            // 5. Missing token returns 401 Unauthorized
            var unauthRes = await client.GetAsync("/api/User/me");
            Assert.Equal(HttpStatusCode.Unauthorized, unauthRes.StatusCode);

            // 6. ExceptionMiddleware returns sanitized 404 JSON when CancelAsync throws NotFoundException
            using (var cancelReq = new HttpRequestMessage(HttpMethod.Patch, "/api/Order/999999/cancel"))
            {
                cancelReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var cancelRes = await client.SendAsync(cancelReq);
                Assert.Equal(HttpStatusCode.NotFound, cancelRes.StatusCode);
                Assert.Equal("application/json", cancelRes.Content.Headers.ContentType?.MediaType);
            }

            // 7. Deactivating user in SQLite invalidates active JWT on next request (OnTokenValidated fail-closed)
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var user = await db.Users.FindAsync(userId);
                Assert.NotNull(user);
                user!.IsActive = false;
                await db.SaveChangesAsync();
            }

            using (var deactivatedReq = new HttpRequestMessage(HttpMethod.Get, "/api/User/me"))
            {
                deactivatedReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var deactivatedRes = await client.SendAsync(deactivatedReq);
                Assert.Equal(HttpStatusCode.Unauthorized, deactivatedRes.StatusCode);
            }
        }

        [Fact]
        public async Task RealProgramPipeline_AuthRateLimit_AllowsConfigured10RequestsAndBlocks11thWith429()
        {
            await using var factory = new ProgramWebApplicationFactory();
            await factory.InitializeAsync();
            using var client = factory.CreateClient();

            for (int i = 0; i < 10; i++)
            {
                var res = await client.PostAsJsonAsync("/api/Auth/login", new
                {
                    email = "nobody@test.com",
                    password = "WrongPassword@1"
                });
                Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
            }

            var throttledRes = await client.PostAsJsonAsync("/api/Auth/login", new
            {
                email = "nobody@test.com",
                password = "WrongPassword@1"
            });
            Assert.Equal(HttpStatusCode.TooManyRequests, throttledRes.StatusCode);
        }

        [Fact]
        public async Task RealProgramPipeline_PaymentRateLimit_PartitionsByAuthenticatedUserId()
        {
            await using var factory = new ProgramWebApplicationFactory();
            await factory.InitializeAsync();

            string token1;
            string token2;
            int order1Id;
            int order2Id;

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var jwt = scope.ServiceProvider.GetRequiredService<IJwtService>();

                var owner = new User
                {
                    Name = "Owner",
                    Email = "owner.rl@test.com",
                    PhoneNumber = "9000000001",
                    PasswordHash = PasswordHasher.Hash("Pass@123"),
                    Role = "Owner",
                    IsActive = true
                };
                var cust1 = new User
                {
                    Name = "Cust 1",
                    Email = "cust1.rl@test.com",
                    PhoneNumber = "9000000002",
                    PasswordHash = PasswordHasher.Hash("Pass@123"),
                    Role = "Customer",
                    IsActive = true
                };
                var cust2 = new User
                {
                    Name = "Cust 2",
                    Email = "cust2.rl@test.com",
                    PhoneNumber = "9000000003",
                    PasswordHash = PasswordHasher.Hash("Pass@123"),
                    Role = "Customer",
                    IsActive = true
                };
                db.Users.AddRange(owner, cust1, cust2);
                await db.SaveChangesAsync();

                var restaurant = new Restaurant
                {
                    Name = "RL Kitchen",
                    Address = "MG Road",
                    PhoneNumber = "9000000004",
                    OwnerId = owner.Id,
                    IsActive = true
                };
                db.Restaurants.Add(restaurant);
                await db.SaveChangesAsync();

                var order1 = new Order
                {
                    UserId = cust1.Id,
                    RestaurantId = restaurant.Id,
                    DeliveryAddress = "Addr 1",
                    PhoneNumber = "9000000002",
                    PaymentMethod = "UPI",
                    TotalAmount = 250m,
                    Status = "Cancelled" // Triggers deterministic 400 after auth/rate-limit middleware passes
                };
                var order2 = new Order
                {
                    UserId = cust2.Id,
                    RestaurantId = restaurant.Id,
                    DeliveryAddress = "Addr 2",
                    PhoneNumber = "9000000003",
                    PaymentMethod = "Cash On Delivery",
                    TotalAmount = 300m,
                    Status = "Pending"
                };
                db.Orders.AddRange(order1, order2);
                await db.SaveChangesAsync();

                order1Id = order1.Id;
                order2Id = order2.Id;
                token1 = jwt.GenerateToken(cust1);
                token2 = jwt.GenerateToken(cust2);
            }

            using var client = factory.CreateClient();

            // Customer 1 uses all 10 permits under real Program.cs "payment" policy (PermitLimit = 10)
            for (int i = 0; i < 10; i++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Payment");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token1);
                req.Content = new StringContent(
                    JsonSerializer.Serialize(new { orderId = order1Id, paymentMethod = "UPI" }),
                    Encoding.UTF8,
                    "application/json");
                var res = await client.SendAsync(req);
                Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
            }

            // 11th request for Customer 1 hits 429 TooManyRequests
            using (var blockedReq = new HttpRequestMessage(HttpMethod.Post, "/api/Payment"))
            {
                blockedReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token1);
                blockedReq.Content = new StringContent(
                    JsonSerializer.Serialize(new { orderId = order1Id, paymentMethod = "UPI" }),
                    Encoding.UTF8,
                    "application/json");
                var blockedRes = await client.SendAsync(blockedReq);
                Assert.Equal(HttpStatusCode.TooManyRequests, blockedRes.StatusCode);
            }

            // Customer 2 is isolated in a separate rate-limit partition and succeeds
            using (var cust2Req = new HttpRequestMessage(HttpMethod.Post, "/api/Payment"))
            {
                cust2Req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token2);
                cust2Req.Content = new StringContent(
                    JsonSerializer.Serialize(new { orderId = order2Id, paymentMethod = "Cash On Delivery" }),
                    Encoding.UTF8,
                    "application/json");
                var cust2Res = await client.SendAsync(cust2Req);
                Assert.Equal(HttpStatusCode.OK, cust2Res.StatusCode);
            }
        }
    }
}
