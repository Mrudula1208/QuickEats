using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickEats.API.Helpers;
using QuickEats.API.Services.Interfaces;

namespace QuickEats.API.Controllers
{
    /// <summary>
    /// Dashboard statistics: Admin sees platform-wide totals, Owner sees data for their own restaurants only.
    /// </summary>
    [Tags("Dashboard")]
    [Authorize(Roles = "Admin,Owner")]
    [Route("api/[controller]")]
    [ApiController]

    public class DashboardController : ControllerBase
    {

        private readonly IDashboardService _dashboardService;

        public DashboardController(

            // Dashboard Service.
            IDashboardService dashboardService

        )
        {

            _dashboardService = dashboardService;

        }

        /// <summary>
        /// Gets dashboard statistics. Admin sees platform-wide data; Owner sees only their own restaurant data.
        /// </summary>

        [HttpGet]

        public async Task<IActionResult> GetDashboard()
        {
            if (User.IsInRole("Owner"))
            {
                if (!User.TryGetUserId(out var ownerId))
                {
                    return Forbid();
                }

                var dashboard = await _dashboardService.GetOwnerDashboardAsync(ownerId);
                return Ok(dashboard);
            }

            if (User.IsInRole("Admin"))
            {
                // Admin gets full platform data.
                var adminDashboard = await _dashboardService.GetDashboardAsync();
                return Ok(adminDashboard);
            }

            return Forbid();

        }

        /// <summary>
        /// Gets full Admin executive dashboard analytics via SQL aggregates (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet("admin-overview")]
        public async Task<IActionResult> GetAdminOverview()
        {
            var overview = await _dashboardService.GetAdminOverviewAsync();
            return Ok(overview);
        }

    }
}