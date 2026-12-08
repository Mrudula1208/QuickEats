namespace QuickEats.API.DTos.Order
{
    public class OrderSummaryDto
    {
        public int Total { get; set; }
        public int Pending { get; set; }
        public int Delivered { get; set; }
        public decimal Revenue { get; set; }
    }
}
