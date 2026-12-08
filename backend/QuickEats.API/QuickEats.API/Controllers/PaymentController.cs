using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuickEats.API.DTos.Payment;
using QuickEats.API.Helpers;
using QuickEats.API.Models;
using QuickEats.API.Services.Interfaces;
using System.Security.Claims;

namespace QuickEats.API.Controllers
{
    /// <summary>
    /// Payment records for orders: create payments (Customer), view/manage them (Admin).
    /// </summary>
    [Tags("Payments")]
    [Authorize]

    [Route("api/[controller]")]
    [ApiController]
    public class PaymentController : ControllerBase
    {
        private readonly IPaymentService _paymentService;
        private readonly IOrderService _orderService;
        private readonly IRestaurantService _restaurantService;
        public PaymentController(IPaymentService paymentService, IOrderService orderService, IRestaurantService restaurantService) {
            _paymentService = paymentService;
            _orderService = orderService;
            _restaurantService = restaurantService;
        }

        /// <summary>
        /// Gets all payments of all users (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var payments = await _paymentService.GetAllAsync();
            return Ok(payments);
        }

        /// <summary>
        /// Gets a paged, filtered, and sorted list of payments (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet("paged")]
        public async Task<IActionResult> GetPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? sortBy = null,
            [FromQuery] bool sortDesc = true,
            [FromQuery] string? search = null,
            [FromQuery] string? status = null,
            [FromQuery] string? method = null)
        {
            var result = await _paymentService.GetPagedAsync(page, pageSize, sortBy, sortDesc, search, status, method);
            return Ok(result);
        }

        /// <summary>
        /// Gets aggregate payment ledger counts and collected revenue (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary()
        {
            var summary = await _paymentService.GetSummaryAsync();
            return Ok(summary);
        }

        /// <summary>
        /// Gets a single payment by id.
        /// </summary>
        /// <param name="id">Payment id.</param>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var payment = await _paymentService.GetByIdAsync(id);
            if (payment == null)
            {
                return NotFound("Payment not found.");
            }

            if (User.IsInRole("Admin"))
                return Ok(payment);

            var currentUserIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(currentUserIdClaim, out var currentUserId))
                return Forbid();

            if (User.IsInRole("Customer"))
            {
                var order = await _orderService.GetByIdAsync(payment.OrderId);
                if (order == null || order.UserId != currentUserId)
                    return Forbid();
                return Ok(payment);
            }

            if (User.IsInRole("Owner"))
            {
                var order = await _orderService.GetByIdAsync(payment.OrderId);
                if (order == null || !await IsOrderOfOwner(order.RestaurantId, currentUserId))
                    return Forbid();
                return Ok(payment);
            }

            return Forbid();
        }

        /// <summary>
        /// Gets the payment of one order.
        /// </summary>
        /// <param name="orderId">Order id.</param>
        [HttpGet("order/{orderId}")]
        public async Task<IActionResult> GetByOrderId(int orderId)
        {
            var payment = await _paymentService.GetByOrderIdAsync(orderId);
            if (payment == null) {
                return NotFound("Payment not found.");

            }

            if (User.IsInRole("Admin"))
                return Ok(payment);

            var currentUserIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!int.TryParse(currentUserIdClaim, out var currentUserId))
                return Forbid();

            if (User.IsInRole("Customer"))
            {
                var order = await _orderService.GetByIdAsync(orderId);
                if (order == null || order.UserId != currentUserId)
                    return Forbid();
                return Ok(payment);
            }

            if (User.IsInRole("Owner"))
            {
                var order = await _orderService.GetByIdAsync(orderId);
                if (order == null || !await IsOrderOfOwner(order.RestaurantId, currentUserId))
                    return Forbid();
                return Ok(payment);
            }

            return Forbid();
        }

        /// <summary>
        /// Gets payments of a specific user (Customer sees own, Admin sees any).
        /// </summary>
        /// <param name="userId">User id.</param>
        [HttpGet("user/{userId}")]
        public async Task<IActionResult> GetByUserId(int userId)
        {
            if (!User.TryGetUserId(out var currentUserId))
                return Forbid();

            if (!User.IsInRole("Admin") && currentUserId != userId)
                return Forbid();

            var payments = await _paymentService.GetByUserIdAsync(userId);
            return Ok(payments);
        }

        /// <summary>
        /// Records a new payment for an order (Customer only).
        /// </summary>
        /// <param name="dto">Payment details (order id, amount, method, status).</param>
        [Authorize(Roles = "Customer")]
        [EnableRateLimiting("payment")]
        [HttpPost]
        public async Task <IActionResult> Create (CreatePaymentDto dto)
        {
            if (!User.TryGetUserId(out var currentUserId))
                return Forbid();

            var order = await _orderService.GetByIdAsync(dto.OrderId);
            if (order == null)
                return NotFound("Order not found.");

            if (order.UserId != currentUserId)
                return Forbid();

            var createdPayment = await _paymentService.CreateAsync(dto);
            return Ok(new
            {
                message = createdPayment.PaymentStatus == "Success"
                    ? "Payment completed successfully."
                    : "Payment recorded as Pending.",
                paymentStatus = createdPayment.PaymentStatus,
                paymentMethod = createdPayment.PaymentMethod,
                orderId = createdPayment.OrderId
            });
        }

        /// <summary>
        /// Updates a payment status (Admin only).
        /// </summary>
        /// <param name="id">Payment id.</param>
        /// <param name="dto">New status (Pending, Success, Failed, Refunded).</param>
        [Authorize(Roles = "Admin")]
        [EnableRateLimiting("payment")]
        [HttpPut("{id}")]
        public async Task <IActionResult>UpdateStatus(int id,UpdatePaymentStatusDto dto)
        {
            await _paymentService.UpdateStatusAsync(id, dto);
            return Ok(new { message = "Payment updated successfully." });
        }

        /// <summary>
        /// Deletes a payment record (Admin only).
        /// </summary>
        /// <param name="id">Payment id.</param>
        [Authorize(Roles = "Admin")]
        [EnableRateLimiting("payment")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            await _paymentService.DeleteAsync(id);
            return Ok(new { message = "Payment deleted successfully." });
        }

        private async Task<bool> IsOrderOfOwner(int restaurantId, int ownerId)
        {
            return await _restaurantService.IsOwnerAsync(restaurantId, ownerId);
        }

    }
}
