using System.ComponentModel.DataAnnotations;

namespace QuickEats.API.DTos.RestaurantRating
{
    public class CreateRestaurantRatingDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Valid restaurant id is required.")]
        public int RestaurantId { get; set; }

        [Range(1, 5, ErrorMessage = "Rating must be between 1 and 5.")]
        public int Rating { get; set; }

        [StringLength(1000, ErrorMessage = "Review cannot exceed 1000 characters.")]
        public string Review { get; set; } = string.Empty;
    }
}
