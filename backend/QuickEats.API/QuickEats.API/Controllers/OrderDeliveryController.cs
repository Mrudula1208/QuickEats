using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using QuickEats.API.DTos.OrderDelivery;
using QuickEats.API.Helpers;
using QuickEats.API.Services.Interfaces;
using System.Security.Claims;

namespace QuickEats.API.Controllers
{
    /// <summary>
    /// Delivery management: assign deliveries (Admin) and update delivery status (Delivery Partner).
    /// </summary>
    [Tags("Deliveries")]
    [Authorize]

    [Route("api/[controller]")]
    [ApiController]
    public class OrderDeliveryController : ControllerBase
    {
        private readonly IOrderDeliveryService _orderDeliveryService;
        private readonly IOrderService _orderService;
        public OrderDeliveryController(IOrderDeliveryService orderDeliveryService, IOrderService orderService)
        {
            _orderDeliveryService = orderDeliveryService;
            _orderService = orderService;
        }
        /// <summary>
        /// Gets all deliveries (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var deliveries = await _orderDeliveryService.GetAllAsync();
            return Ok(deliveries);
        }

        /// <summary>
        /// Gets a paged, filtered, and sorted list of deliveries (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet("paged")]
        public async Task<IActionResult> GetPaged(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? sortBy = null,
            [FromQuery] bool sortDesc = true,
            [FromQuery] string? search = null,
            [FromQuery] string? status = null)
        {
            var result = await _orderDeliveryService.GetPagedAsync(page, pageSize, sortBy, sortDesc, search, status);
            return Ok(result);
        }

        /// <summary>
        /// Gets aggregate delivery status counts (Admin only).
        /// </summary>
        [Authorize(Roles = "Admin")]
        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary()
        {
            var summary = await _orderDeliveryService.GetSummaryAsync();
            return Ok(summary);
        }

        /// <summary>
        /// Gets the deliveries assigned to the logged in Delivery Partner.
        /// </summary>
        [Authorize(Roles = "DeliveryPartner,Delivery Partner")]
        [HttpGet("partner")]
        public async Task<IActionResult> GetPartnerDeliveries()
        {
            if (!User.TryGetUserId(out var partnerId))
                return Forbid();

            var deliveries = await _orderDeliveryService.GetByPartnerIdAsync(partnerId);
            return Ok(deliveries);
        }

        /// <summary>
        /// Gets a single delivery by id (Admin, Delivery Partner, or Customer who placed the order).
        /// </summary>
        /// <param name="id">Delivery id.</param>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var delivery = await _orderDeliveryService.GetByIdAsync(id);
            if (delivery == null)
            {
                return NotFound("Delivery not found.");
            }

            if (User.IsInRole("Admin"))
                return Ok(delivery);

            if (!User.TryGetUserId(out var currentUserId))
                return Forbid();

            if (delivery.DeliveryPartnerId == currentUserId)
                return Ok(delivery);

            if (User.IsInRole("Customer"))
            {
                var order = await _orderService.GetByIdAsync(delivery.OrderId);
                if (order != null && order.UserId == currentUserId)
                    return Ok(delivery);
            }

            return Forbid();
        }

        /// <summary>
        /// Gets the delivery of one order (Admin, Delivery Partner, or Customer who placed the order).
        /// </summary>
        /// <param name="orderId">Order id.</param>
        [HttpGet("order/{orderId}")]
        public async Task <IActionResult> GetByOrderId(int orderId)
        {
            var delivery = await _orderDeliveryService.GetByOrderidAsync(orderId);
            if (delivery == null)
            {
                return NotFound("Delivery not found.");
            }

            if (User.IsInRole("Admin"))
                return Ok(delivery);

            if (!User.TryGetUserId(out var currentUserId))
                return Forbid();

            if (delivery.DeliveryPartnerId == currentUserId)
                return Ok(delivery);

            if (User.IsInRole("Customer"))
            {
                var order = await _orderService.GetByIdAsync(orderId);
                if (order != null && order.UserId == currentUserId)
                    return Ok(delivery);
            }

            return Forbid();
        }

        /// <summary>
        /// Assigns a delivery partner to an order (Admin only).
        /// </summary>
        /// <param name="dto">Order id and delivery partner id.</param>
        [Authorize(Roles = "Admin")]
        [HttpPost]
        public async Task<IActionResult> Create(CreateOrderDeliveryDto dto)
        {
            await _orderDeliveryService.CreateAsync(dto);
            return Ok(new { message = "Delivery created successfully." });
        }

        /// <summary>
        /// Updates the delivery status (Delivery Partner ONLY - the assigned partner).
        /// Transitions: Assigned -> Picked Up -> Out for Delivery -> Delivered.
        /// </summary>
        /// <param name="id">Delivery id.</param>
        /// <param name="dto">New status (Picked Up, Out for Delivery, Delivered).</param>
        [Authorize(Roles = "DeliveryPartner,Delivery Partner")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateStatus(int id, UpdateDeliveryStatusDto dto)
        {
            var delivery = await _orderDeliveryService.GetByIdAsync(id);
            if (delivery == null)
                return NotFound("Delivery not found.");

            if (!User.TryGetUserId(out var currentUserId))
                return Forbid();

            // Only the assigned delivery partner may update this delivery.
            if (delivery.DeliveryPartnerId != currentUserId)
                return Forbid();

            await _orderDeliveryService.UpdateStatusAsync(id, dto);
            return Ok(new { message = "Delivery updated successfully." });
        }

        /// <summary>
        /// Deletes a delivery (Admin only).
        /// </summary>
        /// <param name="id">Delivery id.</param>
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            await _orderDeliveryService.DeleteAsync(id);
            return Ok(new { message = "Delivery deleted successfully." });
        }
    }
}
