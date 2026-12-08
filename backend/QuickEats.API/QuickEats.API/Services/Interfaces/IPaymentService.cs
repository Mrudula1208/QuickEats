using QuickEats.API.Common;
using QuickEats.API.DTos.Payment;

namespace QuickEats.API.Services.Interfaces
{
    public interface IPaymentService
    {
        Task<IEnumerable<PaymentResponseDto>> GetAllAsync();

        Task<PagedResult<PaymentResponseDto>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, string? status = null, string? method = null);

        Task<PaymentSummaryDto> GetSummaryAsync();

        Task<PaymentResponseDto?> GetByIdAsync(int id);

        Task<PaymentResponseDto?> GetByOrderIdAsync(int orderId);

        Task<IEnumerable<PaymentResponseDto>> GetByUserIdAsync(int userId);

        Task<PaymentResponseDto> CreateAsync(CreatePaymentDto dto);

        Task SettlePendingCodPaymentAsync(int orderId, bool saveChanges = true);

        Task HandleOrderCancellationAsync(int orderId, bool saveChanges = false);

        Task UpdateStatusAsync(int id, UpdatePaymentStatusDto dto);

        Task DeleteAsync(int id);
    }
}
