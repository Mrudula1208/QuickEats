using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using QuickEats.API.Common;
using QuickEats.API.DTos.Payment;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services.Interfaces;

namespace QuickEats.API.Services
{
    public class PaymentService : IPaymentService
    {
        private static readonly ConcurrentDictionary<int, SemaphoreSlim> _orderPaymentLocks = new();
        private static readonly Dictionary<string, string> AllowedPaymentMethods = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Cash On Delivery"] = "Cash On Delivery",
            ["UPI"] = "UPI",
            ["Card"] = "Card"
        };
        private static readonly Dictionary<string, string> AllowedPaymentStatuses = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Pending"] = "Pending",
            ["Success"] = "Success",
            ["Failed"] = "Failed",
            ["Refund Pending"] = "Refund Pending",
            ["Refunded"] = "Refunded"
        };
        private static readonly Dictionary<string, HashSet<string>> AllowedStatusTransitions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Pending"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Success", "Failed" },
            ["Success"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Refund Pending" },
            ["Refund Pending"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Refunded" },
            ["Failed"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            ["Refunded"] = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        };

        private readonly IPaymentRepository _paymentRepository;
        private readonly IOrderRepository _orderRepository;
        private readonly IHostEnvironment? _hostEnvironment;
        private readonly IConfiguration? _configuration;

        public PaymentService(
            IPaymentRepository paymentRepository,
            IOrderRepository orderRepository,
            IHostEnvironment? hostEnvironment = null,
            IConfiguration? configuration = null)
        {
            _paymentRepository = paymentRepository;
            _orderRepository = orderRepository;
            _hostEnvironment = hostEnvironment;
            _configuration = configuration;
        }

        //========================================================
        // Get All Payments
        //========================================================

        public async Task<IEnumerable<PaymentResponseDto>> GetAllAsync()
        {
            var payments = await _paymentRepository.GetAllAsync();
            return payments.Select(ToResponseDto).ToList();
        }

        public async Task<PagedResult<PaymentResponseDto>> GetPagedAsync(
            int page,
            int pageSize,
            string? sortBy,
            bool sortDesc,
            string? search = null,
            string? status = null,
            string? method = null)
        {
            var pagedResult = await _paymentRepository.GetPagedAsync(page, pageSize, sortBy, sortDesc, search, status, method);
            return new PagedResult<PaymentResponseDto>
            {
                Items = pagedResult.Items.Select(ToResponseDto).ToList(),
                TotalCount = pagedResult.TotalCount,
                Page = pagedResult.Page,
                PageSize = pagedResult.PageSize
            };
        }

        public async Task<PaymentSummaryDto> GetSummaryAsync()
        {
            return await _paymentRepository.GetSummaryAsync();
        }

        private static PaymentResponseDto ToResponseDto(Payment payment)
        {
            return new PaymentResponseDto
            {
                Id = payment.Id,
                OrderId = payment.OrderId,
                Amount = payment.Amount,
                PaymentMethod = payment.PaymentMethod,
                PaymentStatus = payment.PaymentStatus,
                PaidAt = payment.PaidAt
            };
        }

        //========================================================
        // Get Payment By Id
        //========================================================

        public async Task<PaymentResponseDto?> GetByIdAsync(int id)
        {
            var payment = await _paymentRepository.GetByIdAsync(id);

            if (payment == null)
                return null;

            return new PaymentResponseDto
            {
                Id = payment.Id,
                OrderId = payment.OrderId,
                Amount = payment.Amount,
                PaymentMethod = payment.PaymentMethod,
                PaymentStatus = payment.PaymentStatus,
                PaidAt = payment.PaidAt
            };
        }

        //========================================================
        // Get Payment By Order Id
        //========================================================

        public async Task<PaymentResponseDto?> GetByOrderIdAsync(int orderId)
        {
            var payment = await _paymentRepository.GetByOrderIdAsync(orderId);

            if (payment == null)
                return null;

            return new PaymentResponseDto
            {
                Id = payment.Id,
                OrderId = payment.OrderId,
                Amount = payment.Amount,
                PaymentMethod = payment.PaymentMethod,
                PaymentStatus = payment.PaymentStatus,
                PaidAt = payment.PaidAt
            };
        }

        //========================================================
        // Get Payments By User Id
        //========================================================

        public async Task<IEnumerable<PaymentResponseDto>> GetByUserIdAsync(int userId)
        {
            var payments = await _paymentRepository.GetByUserIdAsync(userId);

            return payments.Select(p => new PaymentResponseDto
            {
                Id = p.Id,
                OrderId = p.OrderId,
                Amount = p.Amount,
                PaymentMethod = p.PaymentMethod,
                PaymentStatus = p.PaymentStatus,
                PaidAt = p.PaidAt
            });
        }

        public async Task<PaymentResponseDto> CreateAsync(CreatePaymentDto dto)
        {
            var normalizedMethod = NormalizePaymentMethod(dto.PaymentMethod);

            var orderLock = _orderPaymentLocks.GetOrAdd(dto.OrderId, _ => new SemaphoreSlim(1, 1));
            await orderLock.WaitAsync();
            try
            {
                await using var transaction = await _paymentRepository.BeginSerializableTransactionAsync();

                // Get Order
                var order = await _orderRepository.GetByIdAsync(dto.OrderId);

                if (order == null)
                {
                    throw new NotFoundException($"Order with Id {dto.OrderId} not found.");
                }

                if (string.Equals(order.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BadRequestException("Cannot create payment for a cancelled order.");
                }

                if (!string.IsNullOrWhiteSpace(order.PaymentMethod))
                {
                    var orderMethod = AllowedPaymentMethods.TryGetValue(order.PaymentMethod.Trim(), out var canonicalOrderMethod)
                        ? canonicalOrderMethod
                        : order.PaymentMethod.Trim();

                    if (!string.Equals(orderMethod, normalizedMethod, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new BadRequestException(
                            $"Payment method \"{normalizedMethod}\" does not match order #{order.Id} payment method \"{orderMethod}\".");
                    }
                }

                var existingPayment = await _paymentRepository.GetByOrderIdAsync(dto.OrderId);
                if (existingPayment != null &&
                    !string.Equals(existingPayment.PaymentStatus, "Failed", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BadRequestException($"A payment record already exists for order #{dto.OrderId}.");
                }

                var paymentStatus = ResolveInitialPaymentStatus(normalizedMethod);

                var payment = new Payment
                {
                    OrderId = dto.OrderId,

                    // Take amount from Order table
                    Amount = order.TotalAmount,

                    PaymentMethod = normalizedMethod,

                    PaymentStatus = paymentStatus,

                    PaidAt = DateTime.UtcNow
                };

                await _paymentRepository.AddAsync(payment);
                await _paymentRepository.SaveChangesAsync();

                if (transaction != null)
                {
                    await transaction.CommitAsync();
                }

                return new PaymentResponseDto
                {
                    Id = payment.Id,
                    OrderId = payment.OrderId,
                    Amount = payment.Amount,
                    PaymentMethod = payment.PaymentMethod,
                    PaymentStatus = payment.PaymentStatus,
                    PaidAt = payment.PaidAt
                };
            }
            finally
            {
                orderLock.Release();
            }
        }

        internal static string NormalizePaymentMethod(string? paymentMethod)
        {
            if (string.IsNullOrWhiteSpace(paymentMethod) ||
                !AllowedPaymentMethods.TryGetValue(paymentMethod.Trim(), out var canonical))
            {
                throw new BadRequestException("Invalid payment method. Allowed methods are: Cash On Delivery, UPI, Card.");
            }

            return canonical;
        }

        private string ResolveInitialPaymentStatus(string normalizedMethod)
        {
            if (string.Equals(normalizedMethod, "Cash On Delivery", StringComparison.OrdinalIgnoreCase))
            {
                return "Pending";
            }

            // No payment gateway is integrated. Non-COD methods remain Pending in Production
            // and may simulate Success only in local Development when explicitly enabled.
            bool isDevelopment = _hostEnvironment?.IsDevelopment() == true;
            bool allowSimulatedSuccess = _configuration?.GetValue<bool>("Payments:AllowSimulatedSuccess") == true;

            return isDevelopment && allowSimulatedSuccess ? "Success" : "Pending";
        }

        public async Task SettlePendingCodPaymentAsync(int orderId, bool saveChanges = true)
        {
            var order = await _orderRepository.GetByIdAsync(orderId);
            if (order != null && string.Equals(order.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var payment = await _paymentRepository.GetByOrderIdAsync(orderId);
            if (payment != null &&
                string.Equals(payment.PaymentMethod, "Cash On Delivery", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(payment.PaymentStatus, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                payment.PaymentStatus = "Success";
                payment.PaidAt = DateTime.UtcNow;
                _paymentRepository.Update(payment);
                if (saveChanges)
                {
                    await _paymentRepository.SaveChangesAsync();
                }
            }
        }

        public async Task HandleOrderCancellationAsync(int orderId, bool saveChanges = false)
        {
            var payment = await _paymentRepository.GetByOrderIdAsync(orderId);
            if (payment == null)
            {
                return;
            }

            if (string.Equals(payment.PaymentStatus, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                payment.PaymentStatus = "Failed";
                _paymentRepository.Update(payment);
                if (saveChanges)
                {
                    await _paymentRepository.SaveChangesAsync();
                }
            }
            else if (string.Equals(payment.PaymentStatus, "Success", StringComparison.OrdinalIgnoreCase) &&
                     !string.Equals(payment.PaymentMethod, "Cash On Delivery", StringComparison.OrdinalIgnoreCase))
            {
                payment.PaymentStatus = "Refund Pending";
                _paymentRepository.Update(payment);
                if (saveChanges)
                {
                    await _paymentRepository.SaveChangesAsync();
                }
            }
        }

      
        public async Task UpdateStatusAsync(int id, UpdatePaymentStatusDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.PaymentStatus) ||
                !AllowedPaymentStatuses.TryGetValue(dto.PaymentStatus.Trim(), out var targetStatus))
            {
                throw new BadRequestException("Invalid payment status. Allowed values are: Pending, Success, Failed, Refund Pending, Refunded.");
            }

            var payment = await _paymentRepository.GetByIdAsync(id);

            if (payment == null)
            {
                throw new NotFoundException($"Payment with Id {id} not found.");
            }

            if (string.Equals(payment.PaymentStatus, targetStatus, StringComparison.OrdinalIgnoreCase))
            {
                throw new BadRequestException($"Payment is already in \"{targetStatus}\" state.");
            }

            if (!AllowedStatusTransitions.TryGetValue(payment.PaymentStatus, out var validNext) ||
                !validNext.Contains(targetStatus))
            {
                throw new BadRequestException(
                    $"Invalid payment status transition: \"{payment.PaymentStatus}\" -> \"{targetStatus}\".");
            }

            if (string.Equals(targetStatus, "Success", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(payment.PaymentMethod, "Cash On Delivery", StringComparison.OrdinalIgnoreCase))
            {
                var order = await _orderRepository.GetByIdAsync(payment.OrderId);
                if (order == null || !string.Equals(order.Status, "Delivered", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BadRequestException("Cash On Delivery payments can only be marked Success after the order is Delivered.");
                }
            }

            if (string.Equals(targetStatus, "Refunded", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(targetStatus, "Refund Pending", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(payment.PaymentMethod, "Cash On Delivery", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BadRequestException("Cash On Delivery payments cannot transition through online refund states.");
                }

                var order = await _orderRepository.GetByIdAsync(payment.OrderId);
                if (order == null || !string.Equals(order.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    throw new BadRequestException("Payments can only transition to Refund Pending or Refunded when the associated order is Cancelled.");
                }
            }

            payment.PaymentStatus = targetStatus;
            if (string.Equals(targetStatus, "Success", StringComparison.OrdinalIgnoreCase))
            {
                payment.PaidAt = DateTime.UtcNow;
            }

            _paymentRepository.Update(payment);

            await _paymentRepository.SaveChangesAsync();
        }

      
        public async Task DeleteAsync(int id)
        {
            var payment = await _paymentRepository.GetByIdAsync(id);

            if (payment == null)
            {
                throw new NotFoundException($"Payment with Id {id} not found.");
            }

            _paymentRepository.Delete(payment);

            await _paymentRepository.SaveChangesAsync();
        }
    }
}