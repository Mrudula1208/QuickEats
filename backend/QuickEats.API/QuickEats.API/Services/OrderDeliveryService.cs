using QuickEats.API.Common;
using QuickEats.API.DTos.Notification;
using QuickEats.API.DTos.Order;
using QuickEats.API.DTos.OrderDelivery;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services.Interfaces;

namespace QuickEats.API.Services
{
    public class OrderDeliveryService : IOrderDeliveryService
    {
        private readonly IOrderDeliveryRepository _orderDeliveryRepository;
        private readonly IOrderRepository _orderRepository;
        private readonly IUserRepository _userRepository;
        private readonly IPaymentService _paymentService;
        private readonly INotificationService _notificationService;

        public OrderDeliveryService(
            IOrderDeliveryRepository orderDeliveryRepository,
            IOrderRepository orderRepository,
            IUserRepository userRepository,
            IPaymentService paymentService,
            INotificationService notificationService)
        {
            _orderDeliveryRepository = orderDeliveryRepository;
            _orderRepository = orderRepository;
            _userRepository = userRepository;
            _paymentService = paymentService;
            _notificationService = notificationService;
        }

        public async Task<IEnumerable<OrderDeliveryResponseDto>> GetAllAsync()
        {
            var deliveries = await _orderDeliveryRepository.GetAllAsync();
            var response = new List<OrderDeliveryResponseDto>();

            foreach (var delivery in deliveries)
            {
                response.Add(ToResponseDto(delivery));
            }
            return response;
        }

        public async Task<PagedResult<OrderDeliveryResponseDto>> GetPagedAsync(
            int page,
            int pageSize,
            string? sortBy,
            bool sortDesc,
            string? search = null,
            string? status = null)
        {
            var pagedResult = await _orderDeliveryRepository.GetPagedAsync(page, pageSize, sortBy, sortDesc, search, status);
            return new PagedResult<OrderDeliveryResponseDto>
            {
                Items = pagedResult.Items.Select(ToResponseDto).ToList(),
                TotalCount = pagedResult.TotalCount,
                Page = pagedResult.Page,
                PageSize = pagedResult.PageSize
            };
        }

        public async Task<OrderDeliverySummaryDto> GetSummaryAsync()
        {
            return await _orderDeliveryRepository.GetSummaryAsync();
        }

        public async Task<OrderDeliveryResponseDto?> GetByIdAsync(int id)
        {
            var delivery = await _orderDeliveryRepository.GetByIdAsync(id);
            if (delivery == null)
            {
                return null;
            }
            return ToResponseDto(delivery);
        }

        public async Task<OrderDeliveryResponseDto?> GetByOrderidAsync(int orderId)
        {
            var delivery = await _orderDeliveryRepository.GetByOrderIdAsync(orderId);
            if (delivery == null)
            {
                return null;
            }
            return ToResponseDto(delivery);
        }

        // All deliveries assigned to one Delivery Partner.
        public async Task<IEnumerable<OrderDeliveryResponseDto>> GetByPartnerIdAsync(int partnerId)
        {
            var deliveries = await _orderDeliveryRepository.GetByPartnerIdAsync(partnerId);
            var response = new List<OrderDeliveryResponseDto>();

            foreach (var delivery in deliveries)
            {
                response.Add(ToResponseDto(delivery));
            }
            return response;
        }

        public async Task CreateAsync(CreateOrderDeliveryDto dto)
        {
            var order = await _orderRepository.GetByIdAsync(dto.OrderId);
            if (order == null)
            {
                throw new NotFoundException($"Order with Id {dto.OrderId} not found.");
            }

            if (order.Status == "Cancelled")
            {
                throw new BadRequestException("Cannot assign delivery to a cancelled order.");
            }

            await OrderService.EnsureOnlineOrderPaidBeforeFulfillmentAsync(order, "Assigned", _paymentService);

            // A delivery partner may only be assigned once the order is Ready for Pickup
            // (or re-assigned while a delivery is still pending pickup).
            var existingDelivery = await _orderDeliveryRepository.GetByOrderIdAsync(dto.OrderId);

            if (existingDelivery == null)
            {
                if (!string.Equals(order.Status, "Ready for Pickup", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BadRequestException(
                        "A delivery partner can only be assigned after the order is Ready for Pickup. " +
                        $"The current order status is \"{order.Status}\".");
                }
            }
            else
            {
                // Reassignment allowed only before the food has been picked up.
                if (!string.Equals(existingDelivery.DeliveryStatus, "Assigned", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BadRequestException(
                        "The delivery partner can only be reassigned while the delivery is still in the Assigned state.");
                }
            }

            var partner = await _userRepository.GetByIdAsync(dto.DeliveryPartnerId);
            if (partner == null)
            {
                throw new NotFoundException($"Delivery partner with Id {dto.DeliveryPartnerId} not found.");
            }

            if (!partner.IsActive)
            {
                throw new BadRequestException("Cannot assign delivery to an inactive delivery partner.");
            }

            if (!string.Equals(partner.Role, "DeliveryPartner", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(partner.Role, "Delivery Partner", StringComparison.OrdinalIgnoreCase))
            {
                throw new BadRequestException("The selected user does not have a DeliveryPartner role.");
            }

            if (existingDelivery != null)
            {
                // Reassign delivery partner
                existingDelivery.DeliveryPartnerId = dto.DeliveryPartnerId;
                existingDelivery.DeliveryStatus = "Assigned";
                existingDelivery.AssignedAt = DateTime.UtcNow;
                existingDelivery.PickedUpAt = null;
                existingDelivery.DeliveredAt = null;
                _orderDeliveryRepository.Update(existingDelivery);
            }
            else
            {
                var delivery = new OrderDelivery
                {
                    OrderId = dto.OrderId,
                    DeliveryPartnerId = dto.DeliveryPartnerId,
                    DeliveryStatus = "Assigned",
                    AssignedAt = DateTime.UtcNow
                };
                await _orderDeliveryRepository.AddAsync(delivery);
            }

            order.Status = "Assigned";
            _orderRepository.Update(order);
            await _orderDeliveryRepository.SaveChangesAsync();

            // Send notification to customer
            await _notificationService.CreateAsync(new CreateNotificationDto
            {
                UserId = order.UserId,
                Title = "Delivery Partner Assigned",
                Message = $"Your order #{order.Id} has been assigned to delivery partner {partner.Name}."
            });
        }

        public async Task UpdateStatusAsync(int id, UpdateDeliveryStatusDto dto)
        {
            var delivery = await _orderDeliveryRepository.GetByIdAsync(id);
            if (delivery == null)
            {
                throw new NotFoundException($"Delivery with Id {id} not found.");
            }

            var linkedOrder = delivery.Order ?? await _orderRepository.GetByIdAsync(delivery.OrderId);
            if (linkedOrder != null && string.Equals(linkedOrder.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                throw new BadRequestException($"Cannot update delivery status because order #{delivery.OrderId} has been cancelled.");
            }

            // Normalise the incoming status.
            string newStatus = OrderService.NormalizeStatus(dto.DeliveryStatus);

            var validStatuses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Assigned", "Picked Up", "Out for Delivery", "Delivered"
            };
            if (!validStatuses.Contains(newStatus))
            {
                throw new BadRequestException($"Invalid delivery status: \"{dto.DeliveryStatus}\".");
            }

            // A delivery partner can only advance one stage at a time.
            var allowedTransitions = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Assigned"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Picked Up" },
                ["Picked Up"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Out for Delivery" },
                ["Out for Delivery"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Delivered" },
                ["Delivered"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { }
            };

            if (string.Equals(newStatus, delivery.DeliveryStatus, StringComparison.OrdinalIgnoreCase))
            {
                throw new BadRequestException($"Delivery is already in \"{newStatus}\" state.");
            }

            if (!allowedTransitions.TryGetValue(delivery.DeliveryStatus, out var nextStatuses) ||
                !nextStatuses.Contains(newStatus))
            {
                throw new BadRequestException(
                    $"Invalid delivery status transition: \"{delivery.DeliveryStatus}\" -> \"{newStatus}\". " +
                    "Deliveries must progress: Assigned -> Picked Up -> Out for Delivery -> Delivered.");
            }

            if (string.Equals(newStatus, "Picked Up", StringComparison.OrdinalIgnoreCase))
            {
                var partner = delivery.DeliveryPartner ?? await _userRepository.GetByIdAsync(delivery.DeliveryPartnerId);
                if (partner != null && !partner.IsActive)
                {
                    throw new BadRequestException("Deactivated delivery partner cannot pick up an assigned order.");
                }
            }

            if (linkedOrder != null)
            {
                await OrderService.EnsureOnlineOrderPaidBeforeFulfillmentAsync(linkedOrder, newStatus, _paymentService);
            }

            delivery.DeliveryStatus = newStatus;

            if (newStatus == "Picked Up")
            {
                delivery.PickedUpAt = DateTime.UtcNow;
            }
            else if (newStatus == "Delivered")
            {
                delivery.DeliveredAt = DateTime.UtcNow;
                await _paymentService.SettlePendingCodPaymentAsync(delivery.OrderId, saveChanges: false);
            }

            _orderDeliveryRepository.Update(delivery);

            // Sync order status
            if (linkedOrder != null)
            {
                linkedOrder.Status = newStatus;
                _orderRepository.Update(linkedOrder);
            }

            // Persist delivery, order status, and any COD settlement in a single SaveChanges unit of work.
            await _orderDeliveryRepository.SaveChangesAsync();

            if (linkedOrder != null)
            {
                // Notify customer of delivery status update
                await _notificationService.CreateAsync(new CreateNotificationDto
                {
                    UserId = linkedOrder.UserId,
                    Title = "Delivery Status Updated",
                    Message = $"Your order #{delivery.OrderId} status is now: {newStatus}."
                });
            }
        }

        public async Task DeleteAsync(int id)
        {
            var delivery = await _orderDeliveryRepository.GetByIdAsync(id);
            if (delivery == null)
            {
                throw new NotFoundException($"Delivery with Id {id} not found.");
            }

            var currentStatus = OrderService.NormalizeStatus(delivery.DeliveryStatus);
            if (string.Equals(currentStatus, "Picked Up", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(currentStatus, "Out for Delivery", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(currentStatus, "Delivered", StringComparison.OrdinalIgnoreCase))
            {
                throw new BadRequestException($"Cannot delete delivery while its status is \"{currentStatus}\".");
            }

            if (string.Equals(currentStatus, "Assigned", StringComparison.OrdinalIgnoreCase))
            {
                var linkedOrder = delivery.Order ?? await _orderRepository.GetByIdAsync(delivery.OrderId);
                if (linkedOrder != null && string.Equals(linkedOrder.Status, "Assigned", StringComparison.OrdinalIgnoreCase))
                {
                    linkedOrder.Status = "Ready for Pickup";
                    _orderRepository.Update(linkedOrder);
                }
            }

            _orderDeliveryRepository.Delete(delivery);
            await _orderDeliveryRepository.SaveChangesAsync();
        }

        // Convert a delivery to the response DTO.
        private OrderDeliveryResponseDto ToResponseDto(OrderDelivery delivery)
        {
            return new OrderDeliveryResponseDto
            {
                Id = delivery.Id,
                OrderId = delivery.OrderId,
                DeliveryPartnerId = delivery.DeliveryPartnerId,
                DeliveryStatus = delivery.DeliveryStatus,
                AssignedAt = delivery.AssignedAt,
                PickedUpAt = delivery.PickedUpAt,
                DeliveredAt = delivery.DeliveredAt,

                DeliveryPartnerName = delivery.DeliveryPartner?.Name ?? "",
                DeliveryPartnerPhone = delivery.DeliveryPartner?.PhoneNumber ?? "",

                RestaurantName = delivery.Order?.Restaurant?.Name ?? "",
                RestaurantAddress = delivery.Order?.Restaurant?.Address ?? "",
                RestaurantPhone = delivery.Order?.Restaurant?.PhoneNumber ?? "",
                CustomerName = delivery.Order?.User?.Name ?? "",
                DeliveryAddress = delivery.Order?.DeliveryAddress ?? "",
                PhoneNumber = delivery.Order?.PhoneNumber ?? "",
                PaymentMethod = delivery.Order?.PaymentMethod ?? "",
                TotalAmount = delivery.Order?.TotalAmount ?? 0,
                OrderStatus = delivery.Order?.Status ?? "",
                OrderCreatedAt = delivery.Order?.CreatedAt ?? DateTime.UtcNow,

                Items = (delivery.Order?.OrderItems ?? new List<OrderItem>())
                    .Select(item => new OrderItemDto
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
