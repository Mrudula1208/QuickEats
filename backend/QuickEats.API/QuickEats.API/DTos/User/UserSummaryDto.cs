namespace QuickEats.API.DTos.User
{
    public class UserSummaryDto
    {
        public int Total { get; set; }
        public int Customers { get; set; }
        public int Owners { get; set; }
        public int Admins { get; set; }
    }
}
