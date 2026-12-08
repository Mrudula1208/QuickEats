namespace QuickEats.API.DTos.Payment
{
    public class PaymentSummaryDto
    {
        public int TotalCount { get; set; }
        public decimal TotalAmount { get; set; }
        public int SuccessfulCount { get; set; }
        public int PendingCount { get; set; }
        public int FailedCount { get; set; }
    }
}
