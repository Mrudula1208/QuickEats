namespace QuickEats.API.DTos.Review
{
    public class ReviewSummaryDto
    {
        public int TotalReviews { get; set; }
        public double AverageRating { get; set; }
        public int ActiveRestaurantsCount { get; set; }
        public Dictionary<int, int> RatingCounts { get; set; } = new()
        {
            [5] = 0,
            [4] = 0,
            [3] = 0,
            [2] = 0,
            [1] = 0
        };
    }
}
