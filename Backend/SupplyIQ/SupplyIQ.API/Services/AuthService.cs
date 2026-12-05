using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SupplyIQ.API.Common;
using SupplyIQ.API.Constants;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.Auth;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Entities.Enums;
using SupplyIQ.API.Settings;

namespace SupplyIQ.API.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly JwtSettings _jwtSettings;

    public AuthService(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IOptions<JwtSettings> jwtOptions)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _jwtSettings = jwtOptions.Value;
    }

    public async Task<ServiceResult<AuthResponseDto>> RegisterCompanyAsync(RegisterCompanyDto dto)
    {
        var companyName = dto.CompanyName.Trim();
        var companyEmail = dto.CompanyEmail.Trim().ToLowerInvariant();
        var fullName = dto.FullName.Trim();
        var managerEmail = dto.Email.Trim().ToLowerInvariant();
        var normalizedManagerEmail = _userManager.NormalizeEmail(managerEmail);

        // 1. Check Company.Email uniqueness (unique index in SQL Server)
        var companyEmailExists = await _dbContext.Companies
            .AsNoTracking()
            .AnyAsync(c => c.Email.ToLower() == companyEmail);

        if (companyEmailExists)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "A company with this email address is already registered.",
                statusCode: 409);
        }

        // 2. Check global user email uniqueness across all tenants (bypass tenant query filter)
        var userEmailExists = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(u => u.NormalizedEmail == normalizedManagerEmail);

        if (userEmailExists)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "A user with this email address already exists.",
                statusCode: 409);
        }

        // 3. Atomic transaction: Company + Initial Manager + Manager Role all succeed or all roll back
        await using var transaction = await _dbContext.Database.BeginTransactionAsync();
        try
        {
            var company = new Company
            {
                Name = companyName,
                Email = companyEmail,
                Status = CompanyStatus.Active,
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.Companies.Add(company);
            await _dbContext.SaveChangesAsync(); // Generates company.CompanyId via SQL Server IDENTITY

            var managerUser = new ApplicationUser
            {
                UserName = managerEmail,
                Email = managerEmail,
                FullName = fullName,
                CompanyId = company.CompanyId,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var createUserResult = await _userManager.CreateAsync(managerUser, dto.Password);
            if (!createUserResult.Succeeded)
            {
                await transaction.RollbackAsync();
                var errors = createUserResult.Errors.Select(e => e.Description);
                return ServiceResult<AuthResponseDto>.Failure(
                    "Failed to create manager account.",
                    statusCode: 400,
                    errors: errors);
            }

            var addRoleResult = await _userManager.AddToRoleAsync(managerUser, AppRoles.Manager);
            if (!addRoleResult.Succeeded)
            {
                await transaction.RollbackAsync();
                var errors = addRoleResult.Errors.Select(e => e.Description);
                return ServiceResult<AuthResponseDto>.Failure(
                    "Failed to assign Manager role.",
                    statusCode: 500,
                    errors: errors);
            }

            await transaction.CommitAsync();

            var response = GenerateAuthResponse(managerUser, company.Name, new[] { AppRoles.Manager });
            return ServiceResult<AuthResponseDto>.Success(response, statusCode: 201);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            await transaction.RollbackAsync();
            return ServiceResult<AuthResponseDto>.Failure(
                "An account with this email already exists.",
                statusCode: 409);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<ServiceResult<AuthResponseDto>> LoginAsync(LoginDto dto)
    {
        var normalizedEmail = _userManager.NormalizeEmail(dto.Email.Trim());

        // Bypass tenant query filter (caller is anonymous) and eager-load Company in one query
        var user = await _dbContext.Users
            .IgnoreQueryFilters()
            .Include(u => u.Company)
            .FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);

        if (user is null)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "Invalid email or password.",
                statusCode: 401);
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "Account is temporarily locked due to multiple failed login attempts. Please try again later.",
                statusCode: 423);
        }

        var isPasswordValid = await _userManager.CheckPasswordAsync(user, dto.Password);
        if (!isPasswordValid)
        {
            await _userManager.AccessFailedAsync(user);
            return ServiceResult<AuthResponseDto>.Failure(
                "Invalid email or password.",
                statusCode: 401);
        }

        if (!user.IsActive)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "This user account has been deactivated. Contact your company manager.",
                statusCode: 403);
        }

        if (user.Company is null || user.Company.Status != CompanyStatus.Active)
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "This company account is currently inactive.",
                statusCode: 403);
        }

        var roles = (await _userManager.GetRolesAsync(user))
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .ToList();

        if (!roles.Any())
        {
            return ServiceResult<AuthResponseDto>.Failure(
                "This user account has no assigned role.",
                statusCode: 403);
        }

        if (user.AccessFailedCount > 0)
        {
            await _userManager.ResetAccessFailedCountAsync(user);
        }

        var response = GenerateAuthResponse(user, user.Company.Name, roles);
        return ServiceResult<AuthResponseDto>.Success(response, statusCode: 200);
    }

    private AuthResponseDto GenerateAuthResponse(ApplicationUser user, string companyName, IList<string> roles)
    {
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_jwtSettings.DurationInMinutes);
        var role = roles.FirstOrDefault() ?? string.Empty;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("CompanyId", user.CompanyId.ToString()),
            new("FullName", user.FullName)
        };

        foreach (var r in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, r));
        }

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.Key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var jwtToken = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        var serializedToken = new JwtSecurityTokenHandler().WriteToken(jwtToken);

        return new AuthResponseDto
        {
            Token = serializedToken,
            ExpiresAtUtc = expiresAtUtc,
            UserId = user.Id,
            CompanyId = user.CompanyId,
            CompanyName = companyName,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Role = role
        };
    }
}
