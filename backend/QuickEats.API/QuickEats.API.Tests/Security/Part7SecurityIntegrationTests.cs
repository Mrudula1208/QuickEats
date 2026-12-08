using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Moq;
using QuickEats.API.Configuration;
using QuickEats.API.Controllers;
using QuickEats.API.DTos.Order;
using QuickEats.API.DTos.Payment;
using QuickEats.API.DTos.User;
using QuickEats.API.Helpers;
using QuickEats.API.Middleware;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services;
using QuickEats.API.Services.Interfaces;
using Xunit;

namespace QuickEats.API.Tests.Security
{
    public class Part7SecurityIntegrationTests
    {
        private const string TestIssuer = "QuickEatsAPI";
        private const string TestAudience = "QuickEatsUsers";
        private const string TestSigningKey = "IntegrationTestJwtKeyWithMoreThan32Chars!";

        private static string BuildJwt(
            int userId,
            string role,
            DateTime expiresUtc,
            string issuer = TestIssuer,
            string audience = TestAudience,
            string signingKey = TestSigningKey)
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, role)
            };
            var creds = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                notBefore: expiresUtc.AddHours(-2),
                expires: expiresUtc,
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        private static async Task<(WebApplication App, HttpClient Client)> StartSecurityTestServerAsync(
            Mock<IUserRepository> userRepoMock,
            Mock<IUserService>? userServiceMock = null,
            Mock<IPaymentService>? paymentServiceMock = null,
            Mock<IOrderService>? orderServiceMock = null)
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Production"
            });
            builder.Configuration["AllowedHosts"] = "*";
            builder.WebHost.UseUrls("http://127.0.0.1:0");

            userServiceMock ??= new Mock<IUserService>();
            userServiceMock.Setup(s => s.GetByIdAsync(It.IsAny<int>()))
                .ReturnsAsync((int id) => new UserResponseDto { Id = id, Email = "user@test.com", Role = "Customer", IsActive = true });

            paymentServiceMock ??= new Mock<IPaymentService>();
            orderServiceMock ??= new Mock<IOrderService>();

            builder.Services.AddSingleton(userRepoMock.Object);
            builder.Services.AddSingleton(userServiceMock.Object);
            builder.Services.AddSingleton(paymentServiceMock.Object);
            builder.Services.AddSingleton(orderServiceMock.Object);
            builder.Services.AddSingleton(Mock.Of<IRestaurantService>());
            builder.Services.Configure<JwtSettings>(opts =>
            {
                opts.Key = TestSigningKey;
                opts.Issuer = TestIssuer;
                opts.Audience = TestAudience;
                opts.ExpiresInMinutes = 60;
            });
            builder.Services.AddSingleton<IJwtService, JwtService>();

            builder.Services.AddControllers().AddApplicationPart(typeof(UserController).Assembly);

            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true,
                        ValidIssuer = TestIssuer,
                        ValidAudience = TestAudience,
                        ClockSkew = TimeSpan.Zero,
                        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSigningKey))
                    };
                    options.Events = new JwtBearerEvents
                    {
                        OnTokenValidated = async context =>
                        {
                            var repo = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                            var (isValid, reason) = await JwtTokenValidator.ValidatePrincipalAsync(context.Principal, repo);
                            if (!isValid)
                            {
                                context.Fail(reason ?? "Invalid session.");
                            }
                        }
                    };
                });
            builder.Services.AddAuthorization();

            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy("auth", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 3,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        }));

                options.AddPolicy("payment", httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.User.TryGetUserId(out var userId)
                            ? $"user:{userId}"
                            : $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = 10,
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0
                        }));
            });

            var app = builder.Build();
            app.UseMiddleware<ExceptionMiddleware>();
            app.Use(async (context, next) =>
            {
                context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
                context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
                context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
                await next();
            });
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseRateLimiter();
            app.MapControllers();
            app.MapGet("/test-throw-internal", () =>
            {
                throw new InvalidOperationException("Internal SQL host details");
            });

            await app.StartAsync();
            var address = app.Urls.First();
            var client = new HttpClient { BaseAddress = new Uri(address) };
            return (app, client);
        }

        [Fact]
        public async Task HttpPipeline_EnforcesJwtSignatureIssuerAudienceExpiryActiveUserRoleAndHeaders()
        {
            var userRepo = new Mock<IUserRepository>();
            userRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new User { Id = 1, Role = "Customer", IsActive = true });
            userRepo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new User { Id = 2, Role = "Customer", IsActive = false });
            userRepo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync((User?)null);
            userRepo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(new User { Id = 4, Role = "Customer", IsActive = true });
            userRepo.Setup(r => r.GetByIdAsync(5)).ThrowsAsync(new Exception("DB timeout"));

            var (app, client) = await StartSecurityTestServerAsync(userRepo);
            try
            {
                // Valid active Customer -> 200 OK + security headers present
                var validToken = BuildJwt(1, "Customer", DateTime.UtcNow.AddMinutes(30));
                using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/User/me"))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", validToken);
                    var res = await client.SendAsync(req);
                    Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                    Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
                    Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
                    Assert.Equal("strict-origin-when-cross-origin", res.Headers.GetValues("Referrer-Policy").Single());
                }

                // Missing token -> 401
                var missingRes = await client.GetAsync("/api/User/me");
                Assert.Equal(HttpStatusCode.Unauthorized, missingRes.StatusCode);

                // Customer calling Admin-only endpoint -> 403 Forbidden
                using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/User"))
                {
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", validToken);
                    var res = await client.SendAsync(req);
                    Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
                }

                // Expired, tampered, wrong issuer, wrong audience, wrong key -> 401 Unauthorized
                var tampered = validToken.Substring(0, validToken.Length - 4) + "xxxx";
                var badTokens = new[]
                {
                    BuildJwt(1, "Customer", DateTime.UtcNow.AddMinutes(-5)),
                    tampered,
                    BuildJwt(1, "Customer", DateTime.UtcNow.AddMinutes(30), issuer: "WrongIssuer"),
                    BuildJwt(1, "Customer", DateTime.UtcNow.AddMinutes(30), audience: "WrongAudience"),
                    BuildJwt(1, "Customer", DateTime.UtcNow.AddMinutes(30), signingKey: "AnotherKeyAlsoGreaterThan32Characters!"),
                    BuildJwt(2, "Customer", DateTime.UtcNow.AddMinutes(30)), // Deactivated user
                    BuildJwt(3, "Customer", DateTime.UtcNow.AddMinutes(30)), // Deleted user
                    BuildJwt(4, "Admin", DateTime.UtcNow.AddMinutes(30)),    // Role changed since login
                    BuildJwt(5, "Customer", DateTime.UtcNow.AddMinutes(30))  // DB failure fail-closed
                };

                foreach (var bad in badTokens)
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, "/api/User/me");
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bad);
                    var res = await client.SendAsync(req);
                    Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
                }

                // ExceptionMiddleware sanitizes InvalidOperationException
                var throwRes = await client.GetAsync("/test-throw-internal");
                Assert.Equal(HttpStatusCode.Conflict, throwRes.StatusCode);
                var throwBody = await throwRes.Content.ReadAsStringAsync();
                Assert.DoesNotContain("Internal SQL host details", throwBody);
            }
            finally
            {
                client.Dispose();
                await app.DisposeAsync();
            }
        }

        [Fact]
        public async Task HttpPipeline_AuthEndpointExceedingRateLimit_Returns429TooManyRequests()
        {
            var userRepo = new Mock<IUserRepository>();
            var userService = new Mock<IUserService>();
            userService.Setup(s => s.LoginAsync(It.IsAny<QuickEats.API.DTos.Auth.LoginRequestDto>()))
                .ReturnsAsync((QuickEats.API.DTos.Auth.LoginResponseDto?)null);

            var (app, client) = await StartSecurityTestServerAsync(userRepo, userService);
            try
            {
                HttpStatusCode lastCode = HttpStatusCode.OK;
                for (int i = 0; i < 4; i++)
                {
                    var payload = new StringContent(
                        "{\"email\":\"nobody@test.com\",\"password\":\"WrongPass123\"}",
                        Encoding.UTF8,
                        "application/json");
                    var res = await client.PostAsync("/api/Auth/login", payload);
                    lastCode = res.StatusCode;
                }

                Assert.Equal(HttpStatusCode.TooManyRequests, lastCode);
            }
            finally
            {
                client.Dispose();
                await app.DisposeAsync();
            }
        }

        [Fact]
        public async Task HttpPipeline_PaymentEndpoint_AllowsNormalRetriesPerUserAndReturns429AboveLimit()
        {
            var userRepo = new Mock<IUserRepository>();
            userRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new User { Id = 1, Role = "Customer", IsActive = true });
            userRepo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(new User { Id = 2, Role = "Customer", IsActive = true });

            var orderService = new Mock<IOrderService>();
            orderService.Setup(o => o.GetByIdAsync(101)).ReturnsAsync(new OrderResponseDto { Id = 101, UserId = 1, TotalAmount = 250m });
            orderService.Setup(o => o.GetByIdAsync(102)).ReturnsAsync(new OrderResponseDto { Id = 102, UserId = 2, TotalAmount = 300m });

            var paymentService = new Mock<IPaymentService>();
            paymentService.Setup(p => p.CreateAsync(It.IsAny<CreatePaymentDto>()))
                .ReturnsAsync((CreatePaymentDto dto) => new PaymentResponseDto
                {
                    Id = 1,
                    OrderId = dto.OrderId,
                    PaymentMethod = dto.PaymentMethod,
                    PaymentStatus = "Pending"
                });

            var (app, client) = await StartSecurityTestServerAsync(userRepo, null, paymentService, orderService);
            try
            {
                var customer1Token = BuildJwt(1, "Customer", DateTime.UtcNow.AddMinutes(30));
                var customer2Token = BuildJwt(2, "Customer", DateTime.UtcNow.AddMinutes(30));

                // First 10 payment attempts (including normal retries) for Customer #1 succeed without rate blocking
                for (int i = 0; i < 10; i++)
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, "/api/Payment");
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customer1Token);
                    req.Content = new StringContent("{\"orderId\":101,\"paymentMethod\":\"UPI\"}", Encoding.UTF8, "application/json");
                    var res = await client.SendAsync(req);
                    Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                }

                // 11th rapid attempt for Customer #1 is throttled with 429
                using (var blockedReq = new HttpRequestMessage(HttpMethod.Post, "/api/Payment"))
                {
                    blockedReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customer1Token);
                    blockedReq.Content = new StringContent("{\"orderId\":101,\"paymentMethod\":\"UPI\"}", Encoding.UTF8, "application/json");
                    var blockedRes = await client.SendAsync(blockedReq);
                    Assert.Equal(HttpStatusCode.TooManyRequests, blockedRes.StatusCode);
                }

                // Customer #2 is partitioned independently by user ID and is not blocked
                using (var otherUserReq = new HttpRequestMessage(HttpMethod.Post, "/api/Payment"))
                {
                    otherUserReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", customer2Token);
                    otherUserReq.Content = new StringContent("{\"orderId\":102,\"paymentMethod\":\"UPI\"}", Encoding.UTF8, "application/json");
                    var otherUserRes = await client.SendAsync(otherUserReq);
                    Assert.Equal(HttpStatusCode.OK, otherUserRes.StatusCode);
                }
            }
            finally
            {
                client.Dispose();
                await app.DisposeAsync();
            }
        }
    }
}
