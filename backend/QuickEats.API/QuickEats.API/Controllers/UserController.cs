using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickEats.API.DTos.Auth;
using QuickEats.API.DTos.User;
using QuickEats.API.Helpers;
using QuickEats.API.Services.Interfaces;
using System.Security.Claims;

namespace QuickEats.API.Controllers
{
    /// <summary>
    /// User management: list registered users (Admin) and update profile (any logged in user).
    /// </summary>
    [Tags("Users")]
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class UserController : ControllerBase
    {
        private readonly IUserService _userService;

        public UserController(IUserService userService)
        {
            _userService = userService;
        }

        /// <summary>
        /// Gets all registered users (Admin only). Passwords are never returned.
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var users = await _userService.GetAllAsync();
            return Ok(users);
        }

        /// <summary>
        /// Gets a paged, filtered, and sorted list of registered users (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet("paged")]
        public async Task<IActionResult> GetPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? sortBy = null,
            [FromQuery] bool sortDesc = true,
            [FromQuery] string? search = null,
            [FromQuery] string? role = null,
            [FromQuery] bool? isActive = null)
        {
            var result = await _userService.GetPagedAsync(page, pageSize, sortBy, sortDesc, search, role, isActive);
            return Ok(result);
        }

        /// <summary>
        /// Gets aggregate role counts across all users (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary()
        {
            var summary = await _userService.GetSummaryAsync();
            return Ok(summary);
        }

        /// <summary>
        /// Gets all delivery partners with delivery stats (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet("delivery-partners")]
        public async Task<IActionResult> GetDeliveryPartners()
        {
            var partners = await _userService.GetDeliveryPartnersAsync();
            return Ok(partners);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("delivery-partner")]
        public async Task<IActionResult> CreateDeliveryPartner([FromBody] CreateDeliveryPartnerDto dto)
        {
            var id = await _userService.CreateDeliveryPartnerAsync(dto);
            return Ok(new { message = "Delivery Partner created successfully.", id });
        }

        /// <summary>
        /// Toggles active/inactive status for a user or delivery partner (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpPatch("{id}/toggle-status")]
        public async Task<IActionResult> ToggleUserStatus(int id)
        {
            if (!User.TryGetUserId(out var currentAdminId))
            {
                return Forbid();
            }
            if (id == currentAdminId)
            {
                return BadRequest(new { message = "Admins cannot deactivate or modify status of their own account." });
            }

            var isActive = await _userService.ToggleUserStatusAsync(id);
            return Ok(new { message = $"User is now {(isActive ? "Active" : "Inactive")}.", isActive });
        }

        /// <summary>
        /// Deletes a user by id (Admin only).
        /// </summary>
        /// <param name="id">User id.</param>
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (!User.TryGetUserId(out var currentAdminId))
            {
                return Forbid();
            }
            if (id == currentAdminId)
            {
                return BadRequest(new { message = "Admins cannot delete their own account." });
            }

            await _userService.DeleteAsync(id);
            return Ok(new { message = "User deleted successfully." });
        }

        /// <summary>
        /// Gets the profile of the currently logged in user (any role).
        /// </summary>
        /// <response code="200">The current user's profile (password never returned).</response>
        [HttpGet("me")]
        public async Task<IActionResult> GetMe()
        {
            if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
                return Forbid();

            var user = await _userService.GetByIdAsync(userId);
            if (user == null)
                return NotFound("User not found.");

            return Ok(user);
        }

        /// <summary>
        /// Updates the name and phone number of the currently logged in user.
        /// </summary>
        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
        {
            if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
                return Forbid();

            await _userService.UpdateProfileAsync(userId, dto);

            return Ok(new { message = "Profile updated successfully." });
        }

        /// <summary>
        /// Updates the profile image URL of the logged in user.
        /// </summary>
        /// <param name="dto">New profile image URL.</param>
        [HttpPut("profile-image")]
        public async Task<IActionResult> UpdateProfileImage([FromBody] UpdateProfileImageDto dto)
        {
            if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
                return Forbid();

            await _userService.UpdateProfileImageUrlAsync(userId, dto.ProfileImageUrl);

            return Ok(new { message = "Profile image updated successfully." });
        }
    }
}
