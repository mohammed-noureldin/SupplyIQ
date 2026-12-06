using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.Users;

namespace SupplyIQ.API.Services;

public interface IUserService
{
    Task<ServiceResult<UserResponseDto>> CreateUserAsync(CreateUserDto dto);
    Task<ServiceResult<PagedResult<UserResponseDto>>> GetCompanyUsersAsync(int page = 1, int pageSize = 20);
    Task<ServiceResult<UserResponseDto>> UpdateUserStatusAsync(int userId, UpdateUserStatusDto dto, CancellationToken ct = default);
}
