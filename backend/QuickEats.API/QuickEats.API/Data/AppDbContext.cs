using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using QuickEats.API.Models;

namespace QuickEats.API.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }

        public DbSet<Restaurant> Restaurants { get; set; }

        public DbSet<MenuItem> MenuItems { get; set; }

        public DbSet<Order> Orders { get; set; }

        public DbSet<OrderItem> OrderItems { get; set; }

        public DbSet<Payment> Payments { get; set; }

        public DbSet<RestaurantRating> RestaurantRatings { get; set; }

        public DbSet<OrderDelivery> OrderDeliveries { get; set; }
        public DbSet<AdminOrderOverride> AdminOrderOverrides { get; set; }
        public DbSet<Reviews> Reviews { get; set; }
        public DbSet<WishlistItem> WishlistItems { get; set; }
        public DbSet<Coupon> Coupons { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<SavedAddress> SavedAddresses { get; set; }
        public DbSet<Favorite> Favorites { get; set; }
        public DbSet<Category> Categories { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<MenuItem>()
                .Property(m => m.Price)
                .HasPrecision(18, 2);

            modelBuilder.Entity<MenuItem>()
                .Property(m => m.DiscountPercent)
                .HasPrecision(5, 2);

            modelBuilder.Entity<Order>()
                .Property(o => o.TotalAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<OrderItem>()
                .Property(o => o.UnitPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<OrderItem>()
                .Property(o => o.TotalPrice)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Payment>()
                .Property(p => p.Amount)
                .HasPrecision(18, 2);

            // Restaurant Owner Relationship
            modelBuilder.Entity<Restaurant>()
                .HasOne(r => r.Owner)
                .WithMany()
                .HasForeignKey(r => r.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            // OrderDelivery Relationships
            modelBuilder.Entity<OrderDelivery>()
                .HasOne(od => od.DeliveryPartner)
                .WithMany()
                .HasForeignKey(od => od.DeliveryPartnerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<OrderDelivery>()
                .HasOne(od => od.Order)
                .WithMany(o => o.OrderDeliveries)
                .HasForeignKey(od => od.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // AdminOrderOverride audit relationships
            modelBuilder.Entity<AdminOrderOverride>()
                .HasOne(a => a.Order)
                .WithMany()
                .HasForeignKey(a => a.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<AdminOrderOverride>()
                .HasOne(a => a.Admin)
                .WithMany()
                .HasForeignKey(a => a.AdminId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Restaurant>()
                .Property(r => r.DeliveryCharge)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Restaurant>()
                .Property(r => r.MinimumOrder)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Coupon>()
                .Property(c => c.MinimumOrderAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Coupon>()
                .Property(c => c.DiscountAmount)
                .HasPrecision(18, 2);

            // Unique indexes and bounded string lengths for database integrity
            modelBuilder.Entity<User>()
                .Property(u => u.Email)
                .HasMaxLength(256);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<Coupon>()
                .Property(c => c.Code)
                .HasMaxLength(64);

            modelBuilder.Entity<Coupon>()
                .HasIndex(c => c.Code)
                .IsUnique();

            modelBuilder.Entity<Category>()
                .Property(c => c.Name)
                .HasMaxLength(100);

            modelBuilder.Entity<Category>()
                .HasIndex(c => c.Name)
                .IsUnique();

            modelBuilder.Entity<Favorite>()
                .HasIndex(f => new { f.UserId, f.RestaurantId })
                .IsUnique();

            modelBuilder.Entity<WishlistItem>()
                .HasIndex(w => new { w.UserId, w.MenuId })
                .IsUnique();

            modelBuilder.Entity<Reviews>()
                .HasIndex(r => new { r.CustomerId, r.RestaurantId })
                .IsUnique();

            modelBuilder.Entity<OrderDelivery>()
                .HasIndex(od => od.OrderId)
                .IsUnique();

            modelBuilder.Entity<Payment>()
                .Property(p => p.PaymentStatus)
                .HasMaxLength(32);

            modelBuilder.Entity<Payment>()
                .HasIndex(p => p.OrderId)
                .IsUnique()
                .HasFilter("[PaymentStatus] <> 'Failed'");

            // Safe foreign keys avoiding SQL Server multiple cascade paths (Error 1785)
            modelBuilder.Entity<Favorite>()
                .HasOne<User>()
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Favorite>()
                .HasOne<Restaurant>()
                .WithMany()
                .HasForeignKey(f => f.RestaurantId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<WishlistItem>()
                .HasOne<User>()
                .WithMany()
                .HasForeignKey(w => w.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<WishlistItem>()
                .HasOne(w => w.Menu)
                .WithMany()
                .HasForeignKey(w => w.MenuId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<WishlistItem>()
                .HasOne<Restaurant>()
                .WithMany()
                .HasForeignKey(w => w.RestaurantId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<SavedAddress>()
                .HasOne<User>()
                .WithMany()
                .HasForeignKey(sa => sa.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Notification>()
                .HasOne<User>()
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Category>().HasData(
                new Category { Id = 1, Name = "Starters" },
                new Category { Id = 2, Name = "Main Course" },
                new Category { Id = 3, Name = "Biryani" },
                new Category { Id = 4, Name = "Pizza" },
                new Category { Id = 5, Name = "Burgers" },
                new Category { Id = 6, Name = "Desserts" },
                new Category { Id = 7, Name = "Beverages" }
            );

            base.OnModelCreating(modelBuilder);
        }
    }
}