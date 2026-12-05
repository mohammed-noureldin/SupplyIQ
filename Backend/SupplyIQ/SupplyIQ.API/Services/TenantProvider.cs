using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace SupplyIQ.API.Services;

/// <summary>
/// Reads CompanyId and UserId from HttpContext.User populated by JwtBearer middleware.
/// </summary>
public class TenantProvider : ITenantProvider
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public TenantProvider(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int? GetCompanyId()
    {
        var companyIdClaim = _httpContextAccessor.HttpContext?
            .User?
            .FindFirst("CompanyId")?
            .Value;

        return int.TryParse(companyIdClaim, out var companyId) ? companyId : null;
    }

    public int? GetUserId()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user is null)
        {
            return null;
        }

        // JwtBearer maps standard JWT "sub" -> ClaimTypes.NameIdentifier by default.
        // Fallback to JwtRegisteredClaimNames.Sub guarantees resilience if claim mapping is ever disabled.
        var userIdClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                          ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

        return int.TryParse(userIdClaim, out var userId) ? userId : null;
    }
}
