using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SupplyIQ.API.DTOs.Auth;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly ITenantProvider _tenantProvider;

    public AuthController(IAuthService authService, ITenantProvider tenantProvider)
    {
        _authService = authService;
        _tenantProvider = tenantProvider;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register([FromBody] RegisterCompanyDto dto)
    {
        var result = await _authService.RegisterCompanyAsync(dto);
        if (!result.Succeeded)
        {
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage, errors = result.Errors });
        }

        return StatusCode(result.StatusCode, result.Data);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        var result = await _authService.LoginAsync(dto);
        if (!result.Succeeded)
        {
            return StatusCode(result.StatusCode, new { message = result.ErrorMessage });
        }

        return Ok(result.Data);
    }

    [HttpGet("me")]
    [Authorize]
    public IActionResult GetCurrentUser()
    {
        var userId = _tenantProvider.GetUserId();
        var companyId = _tenantProvider.GetCompanyId();

        if (!userId.HasValue || !companyId.HasValue)
        {
            return Unauthorized(new { message = "Invalid authentication token claims." });
        }

        var currentUser = new CurrentUserDto
        {
            UserId = userId.Value,
            CompanyId = companyId.Value,
            FullName = User.FindFirstValue("FullName") ?? string.Empty,
            Email = User.FindFirstValue(ClaimTypes.Email)
                    ?? User.FindFirstValue(JwtRegisteredClaimNames.Email)
                    ?? string.Empty,
            Role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty
        };

        return Ok(currentUser);
    }
}
