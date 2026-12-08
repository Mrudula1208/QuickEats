using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickEats.API.Data;
using QuickEats.API.Helpers;
using QuickEats.API.Models;
using QuickEats.API.Repositories;
using Xunit;

namespace QuickEats.API.Tests.Integration
{
    /// <summary>
    /// Relational EF Core tests backed by an isolated in-memory SQLite database.
    /// SQLite verifies EF LINQ translation, pagination, filtered unique indexes, and FK delete rules,
    /// but does not enforce SQL Server-specific DECIMAL SQL Sum translations or SQL Server locking/Error 1785.
    /// </summary>
    public class SqliteRepositoryAndConstraintTests : IAsyncLifetime
    {
        private readonly SqliteConnection _connection = new("DataSource=:memory:");
        private AppDbContext _db = null!;

        public async Task InitializeAsync()
        {
            await _connection.OpenAsync();
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(_connection)
                .Options;
            _db = new AppDbContext(options);
            await _db.Database.EnsureCreatedAsync();
        }

        public async Task DisposeAsync()
        {
            await _db.DisposeAsync();
            await _connection.DisposeAsync();
        }

        private async Task<(User Owner, User Customer, Restaurant Restaurant)> SeedActorGraphAsync()
        {
            var owner = new User
            {
                Name = "Owner One",
                Email = $"owner.{Guid.NewGuid():N}@test.com",
                PhoneNumber = "9000000010",
                PasswordHash = PasswordHasher.Hash("Pass@123"),
                Role = "Owner",
                IsActive = true
            };
            var customer = new User
            {
                Name = "Customer One",
                Email = $"cust.{Guid.NewGuid():N}@test.com",
                PhoneNumber = "9000000020",
                PasswordHash = PasswordHasher.Hash("Pass@123"),
                Role = "Customer",
                IsActive = true
            };
            _db.Users.AddRange(owner, customer);
            await _db.SaveChangesAsync();

            var restaurant = new Restaurant
            {
                Name = "SQLite Kitchen",
                Address = "MG Road",
                PhoneNumber = "9000000030",
                OwnerId = owner.Id,
                IsActive = true
            };
            _db.Restaurants.Add(restaurant);
            await _db.SaveChangesAsync();

            return (owner, customer, restaurant);
        }

        [Fact]
        public async Task FilteredUniquePaymentIndex_AllowsMultipleFailedPayments_BlocksSecondActivePayment()
        {
            var (_, customer, restaurant) = await SeedActorGraphAsync();
            var order = new Order
            {
                UserId = customer.Id,
                RestaurantId = restaurant.Id,
                DeliveryAddress = "Line 1",
                PhoneNumber = "9000000020",
                PaymentMethod = "UPI",
                TotalAmount = 320m,
                Status = "Pending"
            };
            _db.Orders.Add(order);
            await _db.SaveChangesAsync();

            // Multiple Failed attempts for the same order are permitted by [PaymentStatus] <> 'Failed'
            _db.Payments.Add(new Payment { OrderId = order.Id, Amount = 320m, PaymentMethod = "UPI", PaymentStatus = "Failed" });
            await _db.SaveChangesAsync();

            _db.Payments.Add(new Payment { OrderId = order.Id, Amount = 320m, PaymentMethod = "UPI", PaymentStatus = "Failed" });
            await _db.SaveChangesAsync();

            // One non-Failed (Pending) payment succeeds
            _db.Payments.Add(new Payment { OrderId = order.Id, Amount = 320m, PaymentMethod = "UPI", PaymentStatus = "Pending" });
            await _db.SaveChangesAsync();

            // A second non-Failed payment violates the filtered unique index
            _db.Payments.Add(new Payment { OrderId = order.Id, Amount = 320m, PaymentMethod = "UPI", PaymentStatus = "Success" });
            await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
        }

        [Fact]
        public async Task ForeignKeyRules_RestrictDeletingOwnerWithRestaurant_AndCascadeUserOwnedChildren()
        {
            var (owner, customer, _) = await SeedActorGraphAsync();

            // Owner has DeleteBehavior.Restrict on Restaurant.OwnerId (clear tracker so SQLite enforces real FK constraint)
            _db.ChangeTracker.Clear();
            _db.Users.Remove(new User { Id = owner.Id });
            await Assert.ThrowsAsync<DbUpdateException>(() => _db.SaveChangesAsync());
            _db.ChangeTracker.Clear();

            // SavedAddress has DeleteBehavior.Cascade on UserId
            _db.SavedAddresses.Add(new SavedAddress
            {
                UserId = customer.Id,
                CustomerName = "Cust",
                PhoneNumber = "9000000020",
                HouseNumber = "12",
                Area = "Area",
                City = "Mumbai",
                State = "MH",
                Pincode = "400001",
                AddressType = "Home"
            });
            await _db.SaveChangesAsync();

            var trackedCust = await _db.Users.FindAsync(customer.Id);
            _db.Users.Remove(trackedCust!);
            await _db.SaveChangesAsync();

            Assert.Empty(await _db.SavedAddresses.Where(a => a.UserId == customer.Id).ToListAsync());
        }

        [Fact]
        public async Task PaymentRepository_GetPagedGetByOrderIdAndGetByUserId_ExecuteRelationallyOnSqlite()
        {
            var (_, cust1, restaurant) = await SeedActorGraphAsync();
            var cust2 = new User
            {
                Name = "Customer Two",
                Email = "cust2.sqlite@test.com",
                PhoneNumber = "9000000099",
                PasswordHash = PasswordHasher.Hash("Pass@123"),
                Role = "Customer",
                IsActive = true
            };
            _db.Users.Add(cust2);
            await _db.SaveChangesAsync();

            var order1 = new Order { UserId = cust1.Id, RestaurantId = restaurant.Id, DeliveryAddress = "A1", PhoneNumber = "9000000020", PaymentMethod = "UPI", TotalAmount = 100m, Status = "Delivered" };
            var order2 = new Order { UserId = cust1.Id, RestaurantId = restaurant.Id, DeliveryAddress = "A2", PhoneNumber = "9000000020", PaymentMethod = "Card", TotalAmount = 200m, Status = "Cancelled" };
            var order3 = new Order { UserId = cust2.Id, RestaurantId = restaurant.Id, DeliveryAddress = "A3", PhoneNumber = "9000000099", PaymentMethod = "UPI", TotalAmount = 300m, Status = "Pending" };
            _db.Orders.AddRange(order1, order2, order3);
            await _db.SaveChangesAsync();

            // Order 1 has both Failed and Success payments; GetByOrderIdAsync must prioritize Success over Failed
            _db.Payments.AddRange(
                new Payment { OrderId = order1.Id, Amount = 100m, PaymentMethod = "UPI", PaymentStatus = "Failed", PaidAt = DateTime.UtcNow.AddMinutes(-10) },
                new Payment { OrderId = order1.Id, Amount = 100m, PaymentMethod = "UPI", PaymentStatus = "Success", PaidAt = DateTime.UtcNow.AddMinutes(-5) },
                new Payment { OrderId = order2.Id, Amount = 200m, PaymentMethod = "Card", PaymentStatus = "Refunded", PaidAt = DateTime.UtcNow.AddMinutes(-3) },
                new Payment { OrderId = order3.Id, Amount = 300m, PaymentMethod = "UPI", PaymentStatus = "Pending", PaidAt = DateTime.UtcNow.AddMinutes(-1) }
            );
            await _db.SaveChangesAsync();

            var repo = new PaymentRepository(_db);

            var preferred = await repo.GetByOrderIdAsync(order1.Id);
            Assert.NotNull(preferred);
            Assert.Equal("Success", preferred!.PaymentStatus);

            var cust1Payments = (await repo.GetByUserIdAsync(cust1.Id)).ToList();
            Assert.Equal(3, cust1Payments.Count);
            Assert.All(cust1Payments, p => Assert.True(p.OrderId == order1.Id || p.OrderId == order2.Id));

            var pagedUpi = await repo.GetPagedAsync(page: 1, pageSize: 2, sortBy: "paidat", sortDesc: true, search: null, status: "All", method: "UPI");
            Assert.Equal(3, pagedUpi.TotalCount);
            Assert.Equal(2, pagedUpi.Items.Count);
            Assert.All(pagedUpi.Items, p => Assert.Equal("UPI", p.PaymentMethod));
        }

        [Fact]
        public async Task OrderRepository_GetPagedAsync_FiltersAndPagesRelationallyOnSqlite()
        {
            var (_, customer, restaurant) = await SeedActorGraphAsync();
            _db.Orders.AddRange(
                new Order { UserId = customer.Id, RestaurantId = restaurant.Id, DeliveryAddress = "Bandra", PhoneNumber = "9000000020", PaymentMethod = "UPI", TotalAmount = 150m, Status = "Delivered", CreatedAt = DateTime.UtcNow.AddMinutes(-4) },
                new Order { UserId = customer.Id, RestaurantId = restaurant.Id, DeliveryAddress = "Andheri", PhoneNumber = "9000000020", PaymentMethod = "UPI", TotalAmount = 250m, Status = "Delivered", CreatedAt = DateTime.UtcNow.AddMinutes(-3) },
                new Order { UserId = customer.Id, RestaurantId = restaurant.Id, DeliveryAddress = "Powai", PhoneNumber = "9000000020", PaymentMethod = "Card", TotalAmount = 350m, Status = "Delivered", CreatedAt = DateTime.UtcNow.AddMinutes(-2) },
                new Order { UserId = customer.Id, RestaurantId = restaurant.Id, DeliveryAddress = "Dadar", PhoneNumber = "9000000020", PaymentMethod = "UPI", TotalAmount = 450m, Status = "Pending", CreatedAt = DateTime.UtcNow.AddMinutes(-1) }
            );
            await _db.SaveChangesAsync();

            var repo = new OrderRepository(_db);
            var page1 = await repo.GetPagedAsync(page: 1, pageSize: 2, sortBy: "createdAt", sortDesc: true, search: null, status: "Delivered");

            Assert.Equal(3, page1.TotalCount);
            Assert.Equal(2, page1.Items.Count);
            Assert.All(page1.Items, o => Assert.Equal("Delivered", o.Status));
        }

        [Fact]
        public async Task PaymentRepository_GetSummaryAsync_DocumentsSqliteDecimalSumLimitation()
        {
            // EF Core 8 SQLite provider does not support SQL translation of Sum(decimal) inside GroupBy.Select,
            // whereas SQL Server translates DECIMAL(18,2) SUM natively. Recording this explicitly prevents false claims.
            var (_, customer, restaurant) = await SeedActorGraphAsync();
            var order = new Order { UserId = customer.Id, RestaurantId = restaurant.Id, DeliveryAddress = "A1", PhoneNumber = "9000000020", PaymentMethod = "UPI", TotalAmount = 100m, Status = "Delivered" };
            _db.Orders.Add(order);
            await _db.SaveChangesAsync();
            _db.Payments.Add(new Payment { OrderId = order.Id, Amount = 100m, PaymentMethod = "UPI", PaymentStatus = "Success" });
            await _db.SaveChangesAsync();

            var repo = new PaymentRepository(_db);
            await Assert.ThrowsAsync<NotSupportedException>(() => repo.GetSummaryAsync());
        }

        [Fact]
        public async Task DatabaseSeeder_PreservesExistingUsersAndSkipsProductionSeedingInSqlite()
        {
            var services = new ServiceCollection();
            services.AddDbContext<AppDbContext>(options => options.UseSqlite(_connection));
            await using var sp = services.BuildServiceProvider();

            // Production: no demo users added
            await DatabaseSeeder.SeedAsync(sp, isDevelopment: false);
            Assert.Empty(await _db.Users.ToListAsync());

            // Pre-existing admin with custom deactivated state and custom password hash
            const string customHash = "$2a$11$existingCustomAdminHashThatMustNeverBeReset";
            _db.Users.Add(new User
            {
                Name = "Custom Admin",
                Email = "admin@gmail.com",
                PhoneNumber = "9999999999",
                PasswordHash = customHash,
                Role = "Admin",
                IsActive = false
            });
            await _db.SaveChangesAsync();

            await DatabaseSeeder.SeedUsersAsync(_db);

            _db.ChangeTracker.Clear();
            var admin = await _db.Users.FirstAsync(u => u.Email == "admin@gmail.com");
            Assert.Equal(customHash, admin.PasswordHash);
            Assert.False(admin.IsActive);
            Assert.Equal("Custom Admin", admin.Name);
            Assert.True(await _db.Users.CountAsync() > 1);
        }
    }
}
