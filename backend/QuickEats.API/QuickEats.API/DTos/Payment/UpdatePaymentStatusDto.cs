using System.ComponentModel.DataAnnotations;

namespace QuickEats.API.DTos.Payment
{
    public class UpdatePaymentStatusDto
    {
        [Required(ErrorMessage = "Payment status is required.")]
        [StringLength(30, ErrorMessage = "Payment status cannot exceed 30 characters.")]
        public string PaymentStatus { get; set; } = string.Empty;
    }
}
