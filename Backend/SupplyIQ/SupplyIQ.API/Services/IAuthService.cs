using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.Auth;

namespace SupplyIQ.API.Services;

public interface IAuthService
{
    Task<ServiceResult<AuthResponseDto>> RegisterCompanyAsync(RegisterCompanyDto dto);
    Task<ServiceResult<AuthResponseDto>> LoginAsync(LoginDto dto);
}
