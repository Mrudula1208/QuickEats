using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuickEats.API.DTos.Auth;
using QuickEats.API.Services.Interfaces;

namespace QuickEats.API.Controllers
{
    /// <summary>
    /// Authentication endpoints: register a new account and log in to receive a JWT token.
    /// </summary>
    [Tags("Authentication")]
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IUserService _userService;

        public AuthController(IUserService userService)
        {
            _userService = userService;
        }

        /// <summary>
        /// Registers a new Customer or Owner (pending Admin approval) account.
        /// Public registration cannot create DeliveryPartner or Admin accounts.
        /// </summary>
        /// <remarks>
        /// Passwords are stored as BCrypt hashes.
        /// </remarks>
        /// <param name="request">Registration details (name, email, phone, password, role).</param>
        /// <returns>A confirmation message.</returns>
        /// <response code="200">Account created successfully.</response>
        /// <response code="400">Validation failed or restricted role requested.</response>
        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("register")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Register(RegisterRequestDto request)
        {
            var requestedRole = string.IsNullOrWhiteSpace(request.Role)
                ? "Customer"
                : request.Role.Trim();

            if (string.Equals(requestedRole, "Customer", StringComparison.OrdinalIgnoreCase))
            {
                request.Role = "Customer";
            }
            else if (string.Equals(requestedRole, "Owner", StringComparison.OrdinalIgnoreCase))
            {
                request.Role = "Owner";
            }
            else
            {
                return BadRequest(new { message = "Public registration is allowed only for Customer or Owner accounts." });
            }

            await _userService.RegisterAsync(request);

            bool pendingApproval = string.Equals(request.Role, "Owner", StringComparison.Ordinal);
            return Ok(new
            {
                message = pendingApproval
                    ? "Owner account registered and is pending Admin approval."
                    : "User registered successfully.",
                pendingApproval
            });
        }

        /// <summary>
        /// Logs a user in and returns a JWT token with basic profile info.
        /// </summary>
        /// <param name="request">Email and password of the account.</param>
        /// <returns>The JWT token plus user id, name, email, role and profile image URL.</returns>
        /// <response code="200">Returns a <see cref="LoginResponseDto"/> with the JWT token.</response>
        /// <response code="401">Invalid email or password.</response>
        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("login")]
        [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<IActionResult> Login(LoginRequestDto request)
        {
            // Ask Service to Login User.
            var result = await _userService.LoginAsync(request);

            // Invalid Email or Password.
            if (result == null)
            {
                return Unauthorized("Invalid Email or Password.");
            }

            // Return JWT Token.
            return Ok(result);
        }

    }
}
