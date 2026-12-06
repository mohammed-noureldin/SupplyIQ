using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Constants;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.Users;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Services;

public class UserService : IUserService
{
    private readonly AppDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ITenantProvider _tenantProvider;

    public UserService(
        AppDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        ITenantProvider tenantProvider)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _tenantProvider = tenantProvider;
    }

    public async Task<ServiceResult<UserResponseDto>> CreateUserAsync(CreateUserDto dto)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<UserResponseDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        // Validate role against the 3 fixed SupplyIQ roles and normalize to canonical casing
        var canonicalRole = AppRoles.All.FirstOrDefault(r =>
            string.Equals(r, dto.Role.Trim(), StringComparison.OrdinalIgnoreCase));

        if (canonicalRole is null)
        {
            return ServiceResult<UserResponseDto>.Failure(
                $"Invalid role '{dto.Role}'. Allowed roles: {AppRoles.PurchasingOfficer}, {AppRoles.WarehouseKeeper}.",
                statusCode: 400);
        }

        if (canonicalRole == AppRoles.Manager)
        {
            return ServiceResult<UserResponseDto>.Failure(
                "Managers cannot create another Manager account.",
                statusCode: 403);
        }

        var email = dto.Email.Trim().ToLowerInvariant();
        var normalizedEmail = _userManager.NormalizeEmail(email);

        // Must bypass tenant query filter because Identity enforces global unique email/username
        var emailExists = await _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(u => u.NormalizedEmail == normalizedEmail);

        if (emailExists)
        {
            return ServiceResult<UserResponseDto>.Failure(
                "A user with this email address already exists.",
                statusCode: 409);
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync();
        try
        {
            var newUser = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = dto.FullName.Trim(),
                CompanyId = companyId.Value,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await _userManager.CreateAsync(newUser, dto.Password);
            if (!createResult.Succeeded)
            {
                await transaction.RollbackAsync();
                var errors = createResult.Errors.Select(e => e.Description);
                return ServiceResult<UserResponseDto>.Failure(
                    "Failed to create user account.",
                    statusCode: 400,
                    errors: errors);
            }

            var roleResult = await _userManager.AddToRoleAsync(newUser, canonicalRole);
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync();
                var errors = roleResult.Errors.Select(e => e.Description);
                return ServiceResult<UserResponseDto>.Failure(
                    $"Failed to assign role '{canonicalRole}'.",
                    statusCode: 500,
                    errors: errors);
            }

            await transaction.CommitAsync();

            var response = new UserResponseDto
            {
                Id = newUser.Id,
                CompanyId = newUser.CompanyId,
                FullName = newUser.FullName,
                Email = newUser.Email ?? string.Empty,
                Role = canonicalRole,
                IsActive = newUser.IsActive,
                CreatedAt = newUser.CreatedAt
            };

            return ServiceResult<UserResponseDto>.Success(response, statusCode: 201);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            await transaction.RollbackAsync();
            return ServiceResult<UserResponseDto>.Failure(
                "An account with this email already exists.",
                statusCode: 409);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<ServiceResult<PagedResult<UserResponseDto>>> GetCompanyUsersAsync(int page = 1, int pageSize = 20)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<UserResponseDto>>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Users
            .AsNoTracking()
            .Where(u => u.CompanyId == companyId.Value);

        var totalCount = await query.CountAsync();

        // Single-query projection (avoids N+1 GetRolesAsync calls) with deterministic pagination
        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .ThenByDescending(u => u.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new UserResponseDto
            {
                Id = u.Id,
                CompanyId = u.CompanyId,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Role = _dbContext.UserRoles
                    .Where(ur => ur.UserId == u.Id)
                    .Join(_dbContext.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
                    .FirstOrDefault() ?? string.Empty,
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt
            })
            .ToListAsync();

        var result = new PagedResult<UserResponseDto>
        {
            Items = users,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };

        return ServiceResult<PagedResult<UserResponseDto>>.Success(result, statusCode: 200);
    }

    public async Task<ServiceResult<UserResponseDto>> UpdateUserStatusAsync(
        int userId,
        UpdateUserStatusDto dto,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        var currentUserId = _tenantProvider.GetUserId();
        if (!companyId.HasValue || !currentUserId.HasValue)
        {
            return ServiceResult<UserResponseDto>.Failure(
                "Tenant context or user identity is missing from authentication token.",
                statusCode: 401);
        }

        if (userId == currentUserId.Value && !dto.IsActive)
        {
            return ServiceResult<UserResponseDto>.Failure(
                "You cannot deactivate your own account.",
                statusCode: 400);
        }

        var targetUser = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == userId && u.CompanyId == companyId.Value, ct);

        if (targetUser is null)
        {
            return ServiceResult<UserResponseDto>.Failure(
                $"User {userId} was not found.",
                statusCode: 404);
        }

        var roles = await _dbContext.UserRoles
            .Where(ur => ur.UserId == targetUser.Id)
            .Join(_dbContext.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Name)
            .Where(name => name != null)
            .Select(name => name!)
            .ToListAsync(ct);

        if (!dto.IsActive && roles.Any(r => string.Equals(r, AppRoles.Manager, StringComparison.Ordinal)))
        {
            return ServiceResult<UserResponseDto>.Failure(
                "Manager accounts cannot be deactivated.",
                statusCode: 403);
        }

        targetUser.IsActive = dto.IsActive;
        await _dbContext.SaveChangesAsync(ct);

        var response = new UserResponseDto
        {
            Id = targetUser.Id,
            CompanyId = targetUser.CompanyId,
            FullName = targetUser.FullName,
            Email = targetUser.Email ?? string.Empty,
            Role = roles.FirstOrDefault() ?? string.Empty,
            IsActive = targetUser.IsActive,
            CreatedAt = targetUser.CreatedAt
        };

        return ServiceResult<UserResponseDto>.Success(response, statusCode: 200);
    }
}
