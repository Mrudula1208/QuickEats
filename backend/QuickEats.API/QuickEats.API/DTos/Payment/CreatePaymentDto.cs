using System.ComponentModel.DataAnnotations;

namespace QuickEats.API.DTos.Payment
{
    public class CreatePaymentDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Valid order ID is required.")]
        public int OrderId { get; set; }

        [Required(ErrorMessage = "Payment method is required.")]
        [StringLength(50, ErrorMessage = "Payment method cannot exceed 50 characters.")]
        public string PaymentMethod { get; set; } = string.Empty;
    }
}
