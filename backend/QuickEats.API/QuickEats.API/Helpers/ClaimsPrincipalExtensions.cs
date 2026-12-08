using System.Security.Claims;

namespace QuickEats.API.Helpers
{
    public static class ClaimsPrincipalExtensions
    {
        public static bool TryGetUserId(this ClaimsPrincipal user, out int userId)
        {
            var rawUserId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(rawUserId, out userId);
        }
    }
}
