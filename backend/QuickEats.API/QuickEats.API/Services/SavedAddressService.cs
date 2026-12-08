using QuickEats.API.DTos.SavedAddress;
using QuickEats.API.Exceptions;
using QuickEats.API.Models;
using QuickEats.API.Repositories.Interfaces;
using QuickEats.API.Services.Interfaces;

namespace QuickEats.API.Services
{
    // SavedAddressService
    // Contains the business logic
    // for Saved Addresses.

    public class SavedAddressService : ISavedAddressService
    {
        // Store the SavedAddress Repository.

        private readonly ISavedAddressRepository _addressRepository;

        public SavedAddressService(
            ISavedAddressRepository addressRepository
        )
        {
            _addressRepository = addressRepository;
        }

        // Get all Addresses of one User.

        public async Task<IEnumerable<SavedAddressResponseDto>> GetByUserIdAsync(int userId)
        {
            var addresses = await _addressRepository.GetByUserIdAsync(userId);

            var response = new List<SavedAddressResponseDto>();

            foreach (var address in addresses)
            {
                response.Add(new SavedAddressResponseDto
                {
                    AddressId = address.Id,
                    CustomerName = address.CustomerName,
                    PhoneNumber = address.PhoneNumber,
                    HouseNumber = address.HouseNumber,
                    Area = address.Area,
                    Landmark = address.Landmark,
                    City = address.City,
                    State = address.State,
                    Pincode = address.Pincode,
                    AddressType = address.AddressType,
                    IsDefault = address.IsDefault
                });
            }

            return response;
        }

        // Add a new Address.

        public async Task CreateAsync(int userId, CreateAddressDto dto)
        {
            ValidateAddressDto(dto);

            // First Address is always the Default one.

            var existingAddresses = await _addressRepository.GetByUserIdAsync(userId);

            var isDefault = dto.IsDefault || !existingAddresses.Any();

            if (isDefault)
            {
                await ClearDefaultFlagAsync(existingAddresses);
            }

            var newAddress = new SavedAddress
            {
                UserId = userId,
                CustomerName = dto.CustomerName.Trim(),
                PhoneNumber = dto.PhoneNumber.Trim(),
                HouseNumber = dto.HouseNumber.Trim(),
                Area = dto.Area.Trim(),
                Landmark = dto.Landmark?.Trim() ?? string.Empty,
                City = dto.City.Trim(),
                State = dto.State.Trim(),
                Pincode = dto.Pincode.Trim(),
                AddressType = dto.AddressType.Trim(),
                IsDefault = isDefault
            };

            await _addressRepository.AddAsync(newAddress);
            await _addressRepository.SaveChangesAsync();
        }

        // Update an existing Address owned by the user.

        public async Task UpdateAsync(int userId, int addressId, CreateAddressDto dto)
        {
            ValidateAddressDto(dto);

            var address = await _addressRepository.GetByIdAsync(addressId);
            if (address == null)
                throw new NotFoundException($"Address with Id {addressId} not found.");

            if (address.UserId != userId)
                throw new ForbiddenException("You cannot update another user's address.");

            if (dto.IsDefault && !address.IsDefault)
            {
                var existingAddresses = await _addressRepository.GetByUserIdAsync(userId);
                await ClearDefaultFlagAsync(existingAddresses);
            }

            address.CustomerName = dto.CustomerName.Trim();
            address.PhoneNumber = dto.PhoneNumber.Trim();
            address.HouseNumber = dto.HouseNumber.Trim();
            address.Area = dto.Area.Trim();
            address.Landmark = dto.Landmark?.Trim() ?? string.Empty;
            address.City = dto.City.Trim();
            address.State = dto.State.Trim();
            address.Pincode = dto.Pincode.Trim();
            address.AddressType = dto.AddressType.Trim();
            address.IsDefault = address.IsDefault || dto.IsDefault;

            _addressRepository.Update(address);
            await _addressRepository.SaveChangesAsync();
        }

        private Task ClearDefaultFlagAsync(IEnumerable<SavedAddress> addresses)
        {
            foreach (var addr in addresses)
            {
                if (addr.IsDefault)
                {
                    addr.IsDefault = false;
                    _addressRepository.Update(addr);
                }
            }
            return Task.CompletedTask;
        }

        private static void ValidateAddressDto(CreateAddressDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.CustomerName))
                throw new BadRequestException("Customer name is required.");

            if (string.IsNullOrWhiteSpace(dto.PhoneNumber))
                throw new BadRequestException("Phone number is required.");

            var normalizedPhone = dto.PhoneNumber.Trim();
            if (!System.Text.RegularExpressions.Regex.IsMatch(normalizedPhone, @"^\d{10,15}$"))
                throw new BadRequestException("Phone number must contain 10 to 15 digits.");

            if (string.IsNullOrWhiteSpace(dto.HouseNumber))
                throw new BadRequestException("House number is required.");

            if (string.IsNullOrWhiteSpace(dto.Area))
                throw new BadRequestException("Area is required.");

            if (string.IsNullOrWhiteSpace(dto.City))
                throw new BadRequestException("City is required.");

            if (string.IsNullOrWhiteSpace(dto.State))
                throw new BadRequestException("State is required.");

            if (string.IsNullOrWhiteSpace(dto.Pincode))
                throw new BadRequestException("Pincode is required.");

            if (!System.Text.RegularExpressions.Regex.IsMatch(dto.Pincode, @"^\d{6}$"))
                throw new BadRequestException("Pincode must be exactly 6 digits.");

            if (string.IsNullOrWhiteSpace(dto.AddressType))
                throw new BadRequestException("Address type is required.");
        }

        // Delete one Address.

        public async Task DeleteAsync(int userId, int addressId)
        {
            var address = await _addressRepository.GetByIdAsync(addressId);

            if (address == null)
            {
                throw new NotFoundException($"Address with Id {addressId} not found.");
            }

            // A User can only delete their own Address.

            if (address.UserId != userId)
            {
                throw new ForbiddenException("You cannot delete another user's address.");
            }

            // If the deleted Address was Default, promote the first remaining address in the same unit of work.
            if (address.IsDefault)
            {
                var remaining = (await _addressRepository.GetByUserIdAsync(userId))
                    .Where(a => a.Id != addressId)
                    .OrderBy(a => a.Id)
                    .ToList();

                if (remaining.Any())
                {
                    var newDefault = remaining.First();
                    newDefault.IsDefault = true;
                    _addressRepository.Update(newDefault);
                }
            }

            _addressRepository.Delete(address);
            await _addressRepository.SaveChangesAsync();
        }

        // Set one Address as Default.

        public async Task SetDefaultAsync(int userId, int addressId)
        {
            var addresses = (await _addressRepository.GetByUserIdAsync(userId)).ToList();

            var selected = addresses.FirstOrDefault(a => a.Id == addressId);

            if (selected == null)
            {
                throw new NotFoundException($"Address with Id {addressId} not found.");
            }

            // Remove Default from every Address,
            // then set Default on the selected one.

            foreach (var address in addresses)
            {
                address.IsDefault = address.Id == addressId;
                _addressRepository.Update(address);
            }

            await _addressRepository.SaveChangesAsync();
        }
    }
}
