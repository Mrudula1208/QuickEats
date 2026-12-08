using Microsoft.AspNetCore.Identity;
using QuickEats.API.Common;
using QuickEats.API.DTos.Auth;
using QuickEats.API.DTos.User;
using QuickEats.API.Exceptions;
using QuickEats.API.Helpers;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services.Interfaces;

namespace QuickEats.API.Services
{
    public class UserService : IUserService
    {
        private readonly IUserRepository _userRepository;
        private readonly IJwtService _jwtService;
        private readonly IOrderDeliveryRepository _orderDeliveryRepository;

        public UserService(
            IUserRepository userRepository,
            IJwtService jwtService,
            IOrderDeliveryRepository orderDeliveryRepository)
        {
            _userRepository = userRepository;
            _jwtService = jwtService;
            _orderDeliveryRepository = orderDeliveryRepository;
        }

        public async Task RegisterAsync(RegisterRequestDto request)
        {
            var requestedRole = string.IsNullOrWhiteSpace(request.Role)
                ? "Customer"
                : request.Role.Trim();

            string normalizedRole;
            if (string.Equals(requestedRole, "Customer", StringComparison.OrdinalIgnoreCase))
            {
                normalizedRole = "Customer";
            }
            else if (string.Equals(requestedRole, "Owner", StringComparison.OrdinalIgnoreCase))
            {
                normalizedRole = "Owner";
            }
            else
            {
                throw new BadRequestException("Public registration is allowed only for Customer or Owner accounts.");
            }

            var normalizedEmail = request.Email.Trim();
            var existingUser = await _userRepository.GetByEmailAsync(normalizedEmail);

            if (existingUser != null)
            {
                throw new BadRequestException("User already exists");
            }

            // Customer accounts are active immediately; Owner accounts require Admin approval first.
            var user = new User
            {
                Name = request.Name.Trim(),
                Email = normalizedEmail,
                PhoneNumber = request.PhoneNumber.Trim(),
                PasswordHash = PasswordHasher.Hash(request.Password),
                Role = normalizedRole,
                IsActive = string.Equals(normalizedRole, "Customer", StringComparison.Ordinal)
            };
            await _userRepository.AddAsync(user);
            await _userRepository.SaveChangesAsync();
        }

        public async Task<LoginResponseDto?> LoginAsync(LoginRequestDto request)
        {
            // Find user by Email.
            var user = await _userRepository.GetByEmailAsync(request.Email);

            // User not found.
            if (user == null)
            {
                return null;
            }

            // Verify Password.
            bool isValid = PasswordHasher.Verify(
                request.Password,
                user.PasswordHash);

            // Wrong Password.
            if (!isValid)
            {
                return null;
            }

            // Account inactive check
            if (!user.IsActive)
            {
                throw new ForbiddenException("Your account is deactivated. Please contact support.");
            }

            // JWT Token.
            var token = _jwtService.GenerateToken(user);

            // Return Login Response.
            return new LoginResponseDto
            {
                Id = user.Id,
                Token = token,
                Name = user.Name,
                Email = user.Email,
                Role = user.Role,
                ProfileImageUrl = user.ProfileImageUrl
            };
        }

        public async Task UpdateProfileImageUrlAsync(int userId, string imageUrl)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException("User not found");
            }

            user.ProfileImageUrl = imageUrl?.Trim() ?? string.Empty;
            await _userRepository.UpdateAsync(user);
            await _userRepository.SaveChangesAsync();
        }

        public async Task UpdateProfileAsync(int userId, UpdateProfileDto dto)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException("User not found");
            }

            user.Name = dto.Name.Trim();
            user.PhoneNumber = dto.PhoneNumber.Trim();
            await _userRepository.UpdateAsync(user);
            await _userRepository.SaveChangesAsync();
        }

        public async Task<int> CreateDeliveryPartnerAsync(CreateDeliveryPartnerDto request)
        {
            var normalizedEmail = request.Email.Trim();
            var existing = await _userRepository.GetByEmailAsync(normalizedEmail);
            if (existing != null)
            {
                throw new BadRequestException("A user with this email already exists.");
            }

            var user = new User
            {
                Name = request.Name.Trim(),
                Email = normalizedEmail,
                PhoneNumber = request.PhoneNumber.Trim(),
                PasswordHash = PasswordHasher.Hash(request.Password),
                Role = "DeliveryPartner",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            await _userRepository.AddAsync(user);
            await _userRepository.SaveChangesAsync();
            return user.Id;
        }

        public async Task<bool> ToggleUserStatusAsync(int userId)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                throw new NotFoundException("User not found.");
            }

            user.IsActive = !user.IsActive;
            await _userRepository.UpdateAsync(user);
            await _userRepository.SaveChangesAsync();
            return user.IsActive;
        }

        public async Task<List<DeliveryPartnerSummaryDto>> GetDeliveryPartnersAsync()
        {
            return await _userRepository.GetDeliveryPartnersSummaryAsync();
        }

        public async Task<IEnumerable<UserResponseDto>> GetAllAsync()
        {
            var users = await _userRepository.GetAllAsync();
            return users.Select(ToResponseDto).ToList();
        }

        public async Task<PagedResult<UserResponseDto>> GetPagedAsync(
            int page,
            int pageSize,
            string? sortBy,
            bool sortDesc,
            string? search = null,
            string? role = null,
            bool? isActive = null)
        {
            var pagedResult = await _userRepository.GetPagedAsync(page, pageSize, sortBy, sortDesc, search, role, isActive);
            return new PagedResult<UserResponseDto>
            {
                Items = pagedResult.Items.Select(ToResponseDto).ToList(),
                TotalCount = pagedResult.TotalCount,
                Page = pagedResult.Page,
                PageSize = pagedResult.PageSize
            };
        }

        public async Task<UserSummaryDto> GetSummaryAsync()
        {
            return await _userRepository.GetSummaryAsync();
        }

        public async Task<UserResponseDto?> GetByIdAsync(int id)
        {
            var user = await _userRepository.GetByIdAsync(id);
            if (user == null)
            {
                return null;
            }
            return ToResponseDto(user);
        }

        public async Task DeleteAsync(int id)
        {
            var user = await _userRepository.GetByIdAsync(id);
            if (user == null)
            {
                throw new NotFoundException("User not found.");
            }

            await _userRepository.DeleteAsync(user);
            await _userRepository.SaveChangesAsync();
        }

        private static UserResponseDto ToResponseDto(User user)
        {
            return new UserResponseDto
            {
                Id = user.Id,
                Name = user.Name,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Role = user.Role,
                ProfileImageUrl = user.ProfileImageUrl,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt
            };
        }
    }
}
