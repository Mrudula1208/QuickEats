namespace QuickEats.API.DTOs
{
    public class AdminDashboardOverviewDto
    {
        public int TotalRestaurants { get; set; }
        public int TotalMenus { get; set; }
        public int TotalOrders { get; set; }
        public int TotalUsers { get; set; }
        public decimal TotalRevenue { get; set; }
        public int TotalCustomers { get; set; }
        public int TotalOwners { get; set; }
        public int TotalDeliveryPartners { get; set; }
        public OrderStatusBreakdownDto StatusBreakdown { get; set; } = new();
        public List<RecentAdminOrderDto> RecentOrders { get; set; } = new();
        public List<TopAdminRestaurantDto> TopRestaurants { get; set; } = new();
        public List<TopAdminDishDto> TopDishes { get; set; } = new();
    }

    public class OrderStatusBreakdownDto
    {
        public int Pending { get; set; }
        public int Confirmed { get; set; }
        public int Preparing { get; set; }
        public int Ready { get; set; }
        public int OutForDelivery { get; set; }
        public int Delivered { get; set; }
        public int Cancelled { get; set; }
    }

    public class RecentAdminOrderDto
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int RestaurantId { get; set; }
        public string RestaurantName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class TopAdminRestaurantDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int OrderCount { get; set; }
        public decimal Revenue { get; set; }
        public double Rating { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
    }

    public class TopAdminDishDto
    {
        public string Name { get; set; } = string.Empty;
        public int OrderCount { get; set; }
        public decimal Revenue { get; set; }
        public string RestaurantName { get; set; } = string.Empty;
    }
}
