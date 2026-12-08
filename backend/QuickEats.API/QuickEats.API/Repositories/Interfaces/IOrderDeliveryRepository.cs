using QuickEats.API.Common;
using QuickEats.API.DTos.OrderDelivery;
using QuickEats.API.Models;

namespace QuickEats.API.Repositories.Interfaces
{
    public interface IOrderDeliveryRepository
    {
        Task<IEnumerable<OrderDelivery>> GetAllAsync();
        Task<PagedResult<OrderDelivery>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, string? status = null);
        Task<OrderDeliverySummaryDto> GetSummaryAsync();
        Task<OrderDelivery?> GetByIdAsync(int id);
        Task<OrderDelivery?> GetByOrderIdAsync(int  orderId);
        Task<List<OrderDelivery>> GetByPartnerIdAsync(int partnerId);
        Task AddAsync(OrderDelivery orderDelivery);
        void Update (OrderDelivery orderDelivery);
        void Delete (OrderDelivery orderDelivery);
        Task SaveChangesAsync();
    }
}
