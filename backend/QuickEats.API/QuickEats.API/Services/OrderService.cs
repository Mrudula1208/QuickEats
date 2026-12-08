using Microsoft.Extensions.DependencyInjection;
using QuickEats.API.Common;
using QuickEats.API.DTos.Notification;
using QuickEats.API.DTos.Order;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services.Interfaces;

namespace QuickEats.API.Services
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IMenuRepository _menuRepository;
        private readonly IRestaurantRepository _restaurantRepository;
        private readonly IPaymentService _paymentService;
        private readonly INotificationService _notificationService;
        private readonly ICouponRepository _couponRepository;
        private readonly IOrderDeliveryRepository? _orderDeliveryRepository;
        private readonly Func<TimeOnly>? _currentTimeProvider;

        [ActivatorUtilitiesConstructor]
        public OrderService(
            IOrderRepository orderRepository,
            IMenuRepository menuRepository,
            IRestaurantRepository restaurantRepository,
            IPaymentService paymentService,
            INotificationService notificationService,
            ICouponRepository couponRepository,
            IOrderDeliveryRepository? orderDeliveryRepository = null)
            : this(orderRepository, menuRepository, restaurantRepository, paymentService, notificationService, couponRepository, orderDeliveryRepository, null)
        {
        }

        public OrderService(
            IOrderRepository orderRepository,
            IMenuRepository menuRepository,
            IRestaurantRepository restaurantRepository,
            IPaymentService paymentService,
            INotificationService notificationService,
            ICouponRepository couponRepository,
            IOrderDeliveryRepository? orderDeliveryRepository,
            Func<TimeOnly>? currentTimeProvider)
        {
            _orderRepository = orderRepository;
            _menuRepository = menuRepository;
            _restaurantRepository = restaurantRepository;
            _paymentService = paymentService;
            _notificationService = notificationService;
            _couponRepository = couponRepository;
            _orderDeliveryRepository = orderDeliveryRepository;
            _currentTimeProvider = currentTimeProvider;
        }

        public async Task<IEnumerable<OrderResponseDto>> GetAllAsync()
        {
            var orders = await _orderRepository.GetAllAsync();
            return orders.Select(ToResponseDto).ToList();
        }

        public async Task<PagedResult<OrderResponseDto>> GetPagedAsync(
            int page,
            int pageSize,
            string? sortBy,
            bool sortDesc,
            string? search = null,
            string? status = null)
        {
            var pagedResult = await _orderRepository.GetPagedAsync(page, pageSize, sortBy, sortDesc, search, status);

            var response = pagedResult.Items.Select(ToResponseDto).ToList();

            return new PagedResult<OrderResponseDto>
            {
                Items = response,
                TotalCount = pagedResult.TotalCount,
                Page = pagedResult.Page,
                PageSize = pagedResult.PageSize
            };
        }

        public async Task<OrderSummaryDto> GetSummaryAsync()
        {
            return await _orderRepository.GetSummaryAsync();
        }

        public async Task<OrderResponseDto?> GetByIdAsync(int id)
        {
            var order = await _orderRepository.GetByIdAsync(id);
            if (order == null)
            {
                return null;
            }
            return ToResponseDto(order);
        }

        public async Task<IEnumerable<OrderResponseDto>> GetByUserIdAsync(int userId)
        {
            var orders = await _orderRepository.GetByUserIdAsync(userId);
            return orders.Select(ToResponseDto).ToList();
        }

        public async Task<IEnumerable<OrderResponseDto>> GetByOwnerIdAsync(int ownerId)
        {
            var orders = await _orderRepository.GetByOwnerIdAsync(ownerId);
            return orders.Select(ToResponseDto).ToList();
        }

        public async Task<int> CreateAsync(CreateOrderDto dto, int userId)
        {
            var restaurant = await _restaurantRepository.GetByIdAsync(dto.RestaurantId);
            if (restaurant == null)
            {
                throw new NotFoundException($"Restaurant {dto.RestaurantId} not found.");
            }
            var now = _currentTimeProvider?.Invoke() ?? RestaurantService.GetCurrentLocalTime();
            if (!RestaurantService.ComputeIsOpenNow(restaurant.OpeningTime, restaurant.ClosingTime, restaurant.IsActive, now))
            {
                throw new BadRequestException($"Restaurant \"{restaurant.Name}\" is currently closed or unavailable.");
            }

            if (dto.Items == null || dto.Items.Count == 0)
            {
                throw new BadRequestException("Order must contain at least one item.");
            }

            if (dto.Items.Any(i => i.Quantity <= 0))
            {
                throw new BadRequestException("Item quantity must be greater than 0.");
            }

            var canonicalPaymentMethod = PaymentService.NormalizePaymentMethod(dto.PaymentMethod);

            var aggregatedItems = dto.Items
                .GroupBy(i => i.MenuItemId)
                .Select(g => new
                {
                    MenuItemId = g.Key,
                    Quantity = g.Sum(x => x.Quantity)
                })
                .ToList();

            var order = new Order
            {
                UserId = userId,
                RestaurantId = dto.RestaurantId,
                DeliveryAddress = dto.DeliveryAddress,
                PhoneNumber = dto.PhoneNumber,
                PaymentMethod = canonicalPaymentMethod,
                Status = "Pending",
                CreatedAt = DateTime.UtcNow
            };
            decimal foodTotal = 0;
            var menuItemsById = await _menuRepository.GetByIdsAsync(aggregatedItems.Select(i => i.MenuItemId));

            foreach (var item in aggregatedItems)
            {
                if (item.Quantity > 100)
                {
                    throw new BadRequestException(
                        $"Total quantity for menu item #{item.MenuItemId} cannot exceed 100 per order.");
                }

                if (!menuItemsById.TryGetValue(item.MenuItemId, out var menuItem))
                {
                    throw new NotFoundException(
                        $"Menu Item {item.MenuItemId} not found.");
                }

                // Prevent cross-restaurant item injection: every item must belong
                // to the restaurant the customer is ordering from.
                if (menuItem.RestaurantId != dto.RestaurantId)
                {
                    throw new BadRequestException(
                        $"Menu Item \"{menuItem.Name}\" does not belong to the selected restaurant.");
                }

                if (!menuItem.IsAvailable)
                {
                    throw new BadRequestException(
                        $"Menu Item \"{menuItem.Name}\" is currently unavailable.");
                }

                // Apply the menu discount if any, rounding unit price consistently to 2 decimals.
                decimal discountPercent = menuItem.DiscountPercent;

                decimal unitPrice = menuItem.Price;

                if (discountPercent > 0)
                {
                    unitPrice = Math.Round(
                        unitPrice * (1 - discountPercent / 100m),
                        2,
                        MidpointRounding.AwayFromZero);
                }

                decimal totalPrice =
                    unitPrice * item.Quantity;

                foodTotal += totalPrice;

                var orderItem = new OrderItem
                {
                    MenuItemId = item.MenuItemId,
                    Quantity = item.Quantity,
                    UnitPrice = unitPrice,
                    TotalPrice = totalPrice
                };

                order.OrderItems.Add(orderItem);
            }

            if (restaurant.MinimumOrder > 0 && foodTotal < restaurant.MinimumOrder)
            {
                throw new BadRequestException(
                    $"Minimum order amount for \"{restaurant.Name}\" is ₹{restaurant.MinimumOrder:0.##}.");
            }

            // Server-side coupon verification and discount application.
            // Recalculating the order total on the server prevents client-side price tampering.
            decimal couponDiscount = 0;
            if (!string.IsNullOrWhiteSpace(dto.CouponCode))
            {
                var coupon = await _couponRepository.GetByCodeAsync(dto.CouponCode.Trim());
                if (coupon == null)
                {
                    throw new BadRequestException($"Coupon code \"{dto.CouponCode}\" is invalid.");
                }
                if (!coupon.IsActive)
                {
                    throw new BadRequestException($"Coupon \"{dto.CouponCode}\" is inactive.");
                }
                var couponExpiryUtc = coupon.ExpiryDate.Kind switch
                {
                    DateTimeKind.Utc => coupon.ExpiryDate,
                    DateTimeKind.Local => coupon.ExpiryDate.ToUniversalTime(),
                    _ => DateTime.SpecifyKind(coupon.ExpiryDate, DateTimeKind.Utc)
                };
                if (couponExpiryUtc <= DateTime.UtcNow)
                {
                    throw new BadRequestException($"Coupon \"{dto.CouponCode}\" has expired.");
                }
                if (foodTotal < coupon.MinimumOrderAmount)
                {
                    throw new BadRequestException(
                        $"Coupon \"{dto.CouponCode}\" requires a minimum order amount of {coupon.MinimumOrderAmount:C}.");
                }
                if (coupon.DiscountAmount >= foodTotal)
                {
                    throw new BadRequestException(
                        $"Coupon \"{dto.CouponCode}\" discount cannot be greater than or equal to the order food total.");
                }

                couponDiscount = coupon.DiscountAmount;
            }

            const decimal gstRate = 0.05m;
            const decimal platformFee = 10m;
            const decimal freeDeliveryThreshold = 500m;

            decimal gstAmount = Math.Round(foodTotal * gstRate, 2, MidpointRounding.AwayFromZero);
            decimal deliveryFee = foodTotal >= freeDeliveryThreshold ? 0m : restaurant.DeliveryCharge;

            // Enforce the server-calculated total. Client-supplied TotalAmount is ignored for security.
            order.TotalAmount = Math.Max(0m, foodTotal + gstAmount + platformFee + deliveryFee - couponDiscount);
            await _orderRepository.AddAsync(order);
            await _orderRepository.SaveChangesAsync();

            // Return the new order id.
            return order.Id;
        }


        public async Task UpdateStatusAsync(int id, UpdateOrderStatusDto dto)
        {
            var order = await _orderRepository.GetByIdAsync(id);
            if (order == null)
            {
                throw new NotFoundException($"Order with id {id} not found.");
            }

            string normalizedStatus = NormalizeStatus(dto.Status);

            if (!IsValidStatus(normalizedStatus))
            {
                throw new BadRequestException($"Invalid order status: \"{dto.Status}\".");
            }

            ValidateStatusTransition(order.Status, normalizedStatus);
            await EnsureOnlineOrderPaidBeforeFulfillmentAsync(order, normalizedStatus, _paymentService);

            order.Status = normalizedStatus;

            if (string.Equals(normalizedStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                order.CancelledBy = "Owner";
                order.CancelledAt = DateTime.UtcNow;
                await SyncOrderCancellationAsync(order);
            }

            if (string.Equals(normalizedStatus, "Delivered", StringComparison.OrdinalIgnoreCase))
            {
                await _paymentService.SettlePendingCodPaymentAsync(order.Id, saveChanges: false);
            }

            _orderRepository.Update(order);
            await _orderRepository.SaveChangesAsync();

            var notification = new CreateNotificationDto
            {
                UserId = order.UserId,
                Title = "Order Status Updated",
                Message = $"Your order #{order.Id} status has been updated to {normalizedStatus}."
            };

            await _notificationService.CreateAsync(notification);
        }

        /// <summary>
        /// Applies an Admin-authorised emergency override to the order status.
        /// The override is validated against the same legal lifecycle plus a small
        /// set of "rescue" transitions (e.g. cancel a stuck order) and every
        /// override is persisted to the audit table so nothing happens silently.
        /// </summary>
        public async Task<string> OverrideStatusAsync(int id, string newStatus, string reason, int adminId)
        {
            var order = await _orderRepository.GetByIdAsync(id);
            if (order == null)
            {
                throw new NotFoundException($"Order with id {id} not found.");
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new BadRequestException("A reason is required for an admin override.");
            }

            string normalizedStatus = NormalizeStatus(newStatus);
            if (!IsValidStatus(normalizedStatus))
            {
                throw new BadRequestException($"Invalid order status: \"{newStatus}\".");
            }

            string previousStatus = order.Status;

            // Allow the normal forward transitions plus the admin "rescue" transitions.
            if (!ValidateOverrideTransition(previousStatus, normalizedStatus))
            {
                throw new BadRequestException(
                    $"Admin override from \"{previousStatus}\" to \"{normalizedStatus}\" is not permitted.");
            }

            await EnsureOnlineOrderPaidBeforeFulfillmentAsync(order, normalizedStatus, _paymentService);

            order.Status = normalizedStatus;

            if (string.Equals(normalizedStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                order.CancelledBy = "Admin";
                order.CancelledAt = DateTime.UtcNow;
                await SyncOrderCancellationAsync(order);
            }

            if (string.Equals(normalizedStatus, "Delivered", StringComparison.OrdinalIgnoreCase))
            {
                await _paymentService.SettlePendingCodPaymentAsync(order.Id, saveChanges: false);
            }

            _orderRepository.Update(order);

            // Audit log: who, what, why, when.
            await _orderRepository.AddAdminOverrideAsync(new AdminOrderOverride
            {
                OrderId = order.Id,
                AdminId = adminId,
                FromStatus = previousStatus,
                ToStatus = normalizedStatus,
                Reason = reason,
                CreatedAt = DateTime.UtcNow
            });
            await _orderRepository.SaveChangesAsync();

            // Notify the customer so the status change is never silent.
            var notification = new CreateNotificationDto
            {
                UserId = order.UserId,
                Title = "Order Status Updated",
                Message = $"Your order #{order.Id} status has been updated to {normalizedStatus}."
            };

            await _notificationService.CreateAsync(notification);

            return normalizedStatus;
        }

        /// <summary>
        /// Cancels an order by an Admin (exceptional cases). Admin can cancel
        /// Pending or Confirmed orders, recording who authorised the cancellation.
        /// </summary>
        public async Task AdminCancelAsync(int id, int adminId)
        {
            var order = await _orderRepository.GetByIdAsync(id);
            if (order == null)
            {
                throw new NotFoundException($"Order with id {id} not found.");
            }

            if (order.Status != "Pending" && order.Status != "Confirmed")
            {
                throw new BadRequestException(
                    $"Cannot cancel order with status \"{order.Status}\". Only Pending or Confirmed orders can be cancelled.");
            }

            string previousStatus = order.Status;
            order.Status = "Cancelled";
            order.CancelledBy = "Admin";
            order.CancelledAt = DateTime.UtcNow;
            await SyncOrderCancellationAsync(order);
            _orderRepository.Update(order);

            await _orderRepository.AddAdminOverrideAsync(new AdminOrderOverride
            {
                OrderId = order.Id,
                AdminId = adminId,
                FromStatus = previousStatus,
                ToStatus = "Cancelled",
                Reason = "Admin cancelled the order.",
                CreatedAt = DateTime.UtcNow
            });
            await _orderRepository.SaveChangesAsync();

            var notification = new CreateNotificationDto
            {
                UserId = order.UserId,
                Title = "Order Cancelled",
                Message = $"Your order #{order.Id} has been cancelled."
            };

            await _notificationService.CreateAsync(notification);
        }

        internal static async Task EnsureOnlineOrderPaidBeforeFulfillmentAsync(
            Order order,
            string targetStatus,
            IPaymentService paymentService)
        {
            if (string.Equals(targetStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (string.Equals(order.PaymentMethod, "Cash On Delivery", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            bool hasSuccessPayment = order.Payments?.Any(p =>
                string.Equals(p.PaymentStatus, "Success", StringComparison.OrdinalIgnoreCase)) == true;

            if (!hasSuccessPayment)
            {
                var activePayment = await paymentService.GetByOrderIdAsync(order.Id);
                hasSuccessPayment = string.Equals(activePayment?.PaymentStatus, "Success", StringComparison.OrdinalIgnoreCase);
            }

            if (!hasSuccessPayment)
            {
                throw new BadRequestException(
                    $"Cannot advance {order.PaymentMethod} order #{order.Id} to \"{targetStatus}\" while payment is not completed (Success).");
            }
        }

        public static string NormalizeStatus(string? status)
        {
            string normalizedStatus = status?.Trim() ?? string.Empty;
            if (string.Equals(normalizedStatus, "Ready", StringComparison.OrdinalIgnoreCase))
                normalizedStatus = "Ready for Pickup";
            else if (string.Equals(normalizedStatus, "OutForDelivery", StringComparison.OrdinalIgnoreCase))
                normalizedStatus = "Out for Delivery";
            else if (string.Equals(normalizedStatus, "PickedUp", StringComparison.OrdinalIgnoreCase))
                normalizedStatus = "Picked Up";

            var validStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Pending", "Confirmed", "Preparing", "Ready for Pickup", "Assigned", "Picked Up", "Out for Delivery", "Delivered", "Cancelled"
            };

            if (validStatuses.Contains(normalizedStatus))
            {
                return validStatuses.First(s => s.Equals(normalizedStatus, StringComparison.OrdinalIgnoreCase));
            }

            return normalizedStatus;
        }

        private static bool IsValidStatus(string status)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Pending", "Confirmed", "Preparing", "Ready for Pickup", "Assigned", "Picked Up", "Out for Delivery", "Delivered", "Cancelled"
            }.Contains(status);
        }

        /// <summary>
        /// Enforces the legal order lifecycle so statuses can only move forward.
        /// Pending -> Confirmed -> Preparing -> Ready for Pickup -> Assigned -> Picked Up -> Out for Delivery -> Delivered.
        /// Cancelled is a terminal state that may only be entered from Pending or Confirmed.
        /// </summary>
        private static void ValidateStatusTransition(string currentStatus, string newStatus)
        {
            if (string.Equals(newStatus, currentStatus, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var allowedTransitions = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Pending"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Confirmed", "Cancelled" },
                ["Confirmed"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Preparing", "Cancelled" },
                ["Preparing"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Ready for Pickup" },
                ["Ready for Pickup"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Assigned" },
                ["Assigned"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Picked Up" },
                ["Picked Up"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Out for Delivery" },
                ["Out for Delivery"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Delivered" },
                ["Delivered"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { },
                ["Cancelled"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { }
            };

            if (!allowedTransitions.TryGetValue(currentStatus, out var nextStatuses) ||
                !nextStatuses.Contains(newStatus))
            {
                throw new BadRequestException(
                    $"Invalid order status transition: \"{currentStatus}\" -> \"{newStatus}\". " +
                    "Order status must advance in sequence: Pending -> Confirmed -> Preparing -> Ready for Pickup -> Assigned -> Picked Up -> Out for Delivery -> Delivered.");
            }
        }

        /// <summary>
        /// Admin override validation: normal forward transitions are always allowed.
        /// In addition Admin may cancel an order from any pre-delivery state (rescue
        /// scenario), but never deliver/pick-up/skip stages or revive a cancelled/completed order.
        /// </summary>
        private static bool ValidateOverrideTransition(string currentStatus, string newStatus)
        {
            if (string.Equals(newStatus, currentStatus, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var activeStatuses = new[] { "Pending", "Confirmed", "Preparing", "Ready for Pickup", "Assigned", "Picked Up", "Out for Delivery" };

            // Rescue: admin may cancel any in-flight (not yet delivered) order.
            if (string.Equals(newStatus, "Cancelled", StringComparison.OrdinalIgnoreCase) &&
                activeStatuses.Contains(currentStatus, StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }

            // Otherwise only the legal forward transitions are allowed.
            try
            {
                ValidateStatusTransition(currentStatus, newStatus);
                return true;
            }
            catch (BadRequestException)
            {
                return false;
            }
        }

        // Customer cancels their own order.
        // Only allowed when status is "Pending" or "Confirmed".
        public async Task CancelAsync(int id, int userId)
        {
            var order = await _orderRepository.GetByIdAsync(id);
            if (order == null)
            {
                throw new NotFoundException($"Order with id {id} not found.");
            }

            // Only the order owner can cancel.
            if (order.UserId != userId)
            {
                throw new ForbiddenException("You can only cancel your own orders.");
            }

            // Only Pending or Confirmed orders can be cancelled.
            // Once Preparing, Out for Delivery, or Delivered, cancellation is not allowed.
            if (order.Status != "Pending" && order.Status != "Confirmed")
            {
                throw new BadRequestException(
                    $"Cannot cancel order with status \"{order.Status}\". Only Pending or Confirmed orders can be cancelled.");
            }

            order.Status = "Cancelled";
            order.CancelledBy = "Customer";
            order.CancelledAt = DateTime.UtcNow;
            await SyncOrderCancellationAsync(order);
            _orderRepository.Update(order);
            await _orderRepository.SaveChangesAsync();

            // Notify the customer about cancellation.
            var notification = new CreateNotificationDto
            {
                UserId = order.UserId,
                Title = "Order Cancelled",
                Message = $"Your order #{order.Id} has been cancelled successfully."
            };

            await _notificationService.CreateAsync(notification);
        }

        private async Task SyncOrderCancellationAsync(Order order)
        {
            await _paymentService.HandleOrderCancellationAsync(order.Id, saveChanges: false);

            var activeDeliveries = order.OrderDeliveries?
                .Where(d => !string.Equals(d.DeliveryStatus, "Delivered", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(d.DeliveryStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                .ToList() ?? new List<OrderDelivery>();

            if (activeDeliveries.Count == 0 && _orderDeliveryRepository != null)
            {
                var delivery = await _orderDeliveryRepository.GetByOrderIdAsync(order.Id);
                if (delivery != null &&
                    !string.Equals(delivery.DeliveryStatus, "Delivered", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(delivery.DeliveryStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    activeDeliveries.Add(delivery);
                }
            }

            foreach (var delivery in activeDeliveries)
            {
                delivery.DeliveryStatus = "Cancelled";
                _orderDeliveryRepository?.Update(delivery);
            }
        }

        public async Task DeleteAsync(int id)
        {
            var order = await _orderRepository.GetByIdAsync(id);

            if (order == null)
            {
                throw new NotFoundException($"Order with id {id} not found.");
            }
            _orderRepository.Delete(order);
            await _orderRepository.SaveChangesAsync();
        }

        // Build the shared response DTO.
        internal static OrderResponseDto ToResponseDto(Order order)
        {
            var delivery = order.OrderDeliveries?.FirstOrDefault();
            var payment = order.Payments?
                .OrderByDescending(p => string.Equals(p.PaymentStatus, "Success", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(p => string.Equals(p.PaymentStatus, "Refund Pending", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(p => string.Equals(p.PaymentStatus, "Pending", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(p => p.Id)
                .FirstOrDefault();

            return new OrderResponseDto
            {
                Id = order.Id,
                UserId = order.UserId,
                CustomerName = order.User?.Name ?? "",
                RestaurantId = order.RestaurantId,
                RestaurantName = order.Restaurant?.Name ?? "",
                DeliveryAddress = order.DeliveryAddress,
                PhoneNumber = order.PhoneNumber,
                PaymentMethod = order.PaymentMethod,
                TotalAmount = order.TotalAmount,
                Status = order.Status,
                PaymentStatus = payment?.PaymentStatus ?? "Pending",
                DeliveryStatus = delivery?.DeliveryStatus ?? "",
                DeliveryPartnerName = delivery?.DeliveryPartner?.Name ?? "",
                CancelledBy = order.CancelledBy,
                CancelledAt = order.CancelledAt,
                CreatedAt = order.CreatedAt,

                Items = order.OrderItems.Select(item => new OrderItemDto
                {
                    MenuItemId = item.MenuItemId,
                    Quantity = item.Quantity,
                    Name = item.MenuItem?.Name ?? "",
                    UnitPrice = item.UnitPrice,
                    TotalPrice = item.TotalPrice
                }).ToList()
            };
        }
    }
}