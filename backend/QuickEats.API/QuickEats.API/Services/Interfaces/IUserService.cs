using QuickEats.API.Common;
using QuickEats.API.DTos.Auth;
using QuickEats.API.DTos.User;

namespace QuickEats.API.Services.Interfaces
{
    public interface IUserService
    {
        Task RegisterAsync(RegisterRequestDto request);
        Task<LoginResponseDto?> LoginAsync(LoginRequestDto request);
        Task<IEnumerable<UserResponseDto>> GetAllAsync();
        Task<PagedResult<UserResponseDto>> GetPagedAsync(int page, int pageSize, string? sortBy, bool sortDesc, string? search = null, string? role = null, bool? isActive = null);
        Task<UserSummaryDto> GetSummaryAsync();
        Task<UserResponseDto?> GetByIdAsync(int id);
        Task DeleteAsync(int id);
        Task UpdateProfileImageUrlAsync(int userId, string imageUrl);
        Task UpdateProfileAsync(int userId, UpdateProfileDto dto);
        Task<int> CreateDeliveryPartnerAsync(CreateDeliveryPartnerDto request);
        Task<bool> ToggleUserStatusAsync(int userId);
        Task<List<DeliveryPartnerSummaryDto>> GetDeliveryPartnersAsync();
    }
}
