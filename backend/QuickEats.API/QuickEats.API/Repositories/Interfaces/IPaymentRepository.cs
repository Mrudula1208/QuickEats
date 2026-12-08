using Microsoft.EntityFrameworkCore.Storage;
using QuickEats.API.Common;
using QuickEats.API.DTos.Payment;
using QuickEats.API.Models;

namespace QuickEats.API.Repositories.Interfaces
{
    public interface IPaymentRepository
    {
        Task<IEnumerable<Payment>> GetAllAsync();
        Task<PagedResult<Payment>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, string? status = null, string? method = null);
        Task<PaymentSummaryDto> GetSummaryAsync();
        Task<Payment?> GetByIdAsync(int id);
        Task<Payment?>GetByOrderIdAsync(int orderId);
        Task<IEnumerable<Payment>> GetByUserIdAsync(int userId);
        Task AddAsync(Payment payment);

        void Update (Payment payment);
        void Delete(Payment payment);
        Task<IDbContextTransaction?> BeginSerializableTransactionAsync();
        Task SaveChangesAsync();
    }
}
