using System.Security.Claims;
using QuickEats.API.Repositories.Interfaces;

namespace QuickEats.API.Helpers
{
    /// <summary>
    /// Validates authenticated JWT principals against current persisted user state
    /// so deactivated, deleted, or role-changed accounts cannot keep using old tokens.
    /// </summary>
    public static class JwtTokenValidator
    {
        public static async Task<(bool IsValid, string? FailureReason)> ValidatePrincipalAsync(
            ClaimsPrincipal? principal,
            IUserRepository userRepository)
        {
            if (principal == null || !principal.TryGetUserId(out var userId))
            {
                return (false, "Token is missing a valid user identifier.");
            }

            var tokenRole = principal.FindFirst(ClaimTypes.Role)?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(tokenRole))
            {
                return (false, "Token is missing a valid role claim.");
            }

            try
            {
                var user = await userRepository.GetByIdAsync(userId);
                if (user == null)
                {
                    return (false, "User account no longer exists.");
                }

                if (!user.IsActive)
                {
                    return (false, "User account is deactivated.");
                }

                if (!string.Equals(user.Role?.Trim(), tokenRole, StringComparison.OrdinalIgnoreCase))
                {
                    return (false, "User role has changed.");
                }

                return (true, null);
            }
            catch
            {
                // Fail closed if user validation cannot be completed.
                return (false, "Unable to validate user session.");
            }
        }
    }
}
