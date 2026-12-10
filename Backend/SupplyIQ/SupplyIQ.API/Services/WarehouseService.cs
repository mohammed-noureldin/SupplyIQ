using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.Warehouses;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Localization;

namespace SupplyIQ.API.Services;

public class WarehouseService : IWarehouseService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly ILanguageContext _language;

    public WarehouseService(
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        ILanguageContext language)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _language = language;
    }

    public async Task<ServiceResult<PagedResult<WarehouseDto>>> GetWarehousesAsync(
        int page = 1,
        int pageSize = 20,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<WarehouseDto>>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var query = _dbContext.Warehouses.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            // البحث بيشتغل باللغتين (عربي/إنجليزي) في الاسم والموقع.
            query = query.Where(w =>
                w.Name.Contains(term) ||
                (w.NameEn != null && w.NameEn.Contains(term)) ||
                (w.Location != null && w.Location.Contains(term)) ||
                (w.LocationEn != null && w.LocationEn.Contains(term)));
        }

        if (isActive.HasValue)
        {
            query = query.Where(w => w.IsActive == isActive.Value);
        }

        var projected = ProjectToDto(
            query
                .OrderBy(w => _language.IsEnglish && !string.IsNullOrEmpty(w.NameEn) ? w.NameEn : w.Name)
                .ThenBy(w => w.WarehouseId),
            _language.IsEnglish);

        var result = await ServiceHelpers.ToPagedResultAsync(projected, page, pageSize, ct);
        return ServiceResult<PagedResult<WarehouseDto>>.Success(result, statusCode: 200);
    }

    public async Task<ServiceResult<WarehouseDto>> GetWarehouseByIdAsync(int warehouseId, CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<WarehouseDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var warehouse = await ProjectToDto(
            _dbContext.Warehouses
                .AsNoTracking()
                .Where(w => w.WarehouseId == warehouseId),
            _language.IsEnglish)
            .FirstOrDefaultAsync(ct);

        if (warehouse is null)
        {
            return ServiceResult<WarehouseDto>.Failure(
                $"Warehouse {warehouseId} was not found.",
                statusCode: 404);
        }

        return ServiceResult<WarehouseDto>.Success(warehouse, statusCode: 200);
    }

    public async Task<ServiceResult<WarehouseDto>> CreateWarehouseAsync(CreateWarehouseDto dto, CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<WarehouseDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var name = dto.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<WarehouseDto>.Failure(
                "Warehouse name is required.",
                statusCode: 400);
        }

        var nameLower = name.ToLower();
        var duplicateExists = await _dbContext.Warehouses
            .AsNoTracking()
            .AnyAsync(w => w.Name.ToLower() == nameLower, ct);

        if (duplicateExists)
        {
            return ServiceResult<WarehouseDto>.Failure(
                $"A warehouse named '{name}' already exists in your company.",
                statusCode: 409);
        }

        var warehouse = new Warehouse
        {
            CompanyId = companyId.Value,
            Name = name,
            Location = ServiceHelpers.NormalizeOptionalText(dto.Location),
            IsActive = dto.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Warehouses.Add(warehouse);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<WarehouseDto>.Failure(
                $"A warehouse named '{name}' already exists in your company.",
                statusCode: 409);
        }

        return ServiceResult<WarehouseDto>.Success(
            MapToDto(warehouse, _language.IsEnglish),
            statusCode: 201);
    }

    public async Task<ServiceResult<WarehouseDto>> UpdateWarehouseAsync(
        int warehouseId,
        UpdateWarehouseDto dto,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<WarehouseDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var warehouse = await _dbContext.Warehouses
            .FirstOrDefaultAsync(w => w.WarehouseId == warehouseId, ct);

        if (warehouse is null)
        {
            return ServiceResult<WarehouseDto>.Failure(
                $"Warehouse {warehouseId} was not found.",
                statusCode: 404);
        }

        var name = dto.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<WarehouseDto>.Failure(
                "Warehouse name is required.",
                statusCode: 400);
        }

        var nameLower = name.ToLower();
        var duplicateExists = await _dbContext.Warehouses
            .AsNoTracking()
            .AnyAsync(w =>
                w.WarehouseId != warehouseId &&
                (w.Name.ToLower() == nameLower ||
                 (w.NameEn != null && w.NameEn.ToLower() == nameLower)),
                ct);

        if (duplicateExists)
        {
            return ServiceResult<WarehouseDto>.Failure(
                $"A warehouse named '{name}' already exists in your company.",
                statusCode: 409);
        }

        if (_language.IsEnglish && !string.IsNullOrEmpty(warehouse.NameEn))
        {
            warehouse.NameEn = name;
        }
        else
        {
            warehouse.Name = name;
        }

        var location = ServiceHelpers.NormalizeOptionalText(dto.Location);
        if (_language.IsEnglish && !string.IsNullOrEmpty(warehouse.LocationEn))
        {
            warehouse.LocationEn = location;
        }
        else
        {
            warehouse.Location = location;
        }

        if (dto.IsActive.HasValue)
        {
            warehouse.IsActive = dto.IsActive.Value;
        }

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<WarehouseDto>.Failure(
                $"A warehouse named '{name}' already exists in your company.",
                statusCode: 409);
        }

        return ServiceResult<WarehouseDto>.Success(MapToDto(warehouse, _language.IsEnglish), statusCode: 200);
    }

    public async Task<ServiceResult<WarehouseDto>> UpdateWarehouseStatusAsync(
        int warehouseId,
        UpdateWarehouseStatusDto dto,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<WarehouseDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var warehouse = await _dbContext.Warehouses
            .FirstOrDefaultAsync(w => w.WarehouseId == warehouseId, ct);

        if (warehouse is null)
        {
            return ServiceResult<WarehouseDto>.Failure(
                $"Warehouse {warehouseId} was not found.",
                statusCode: 404);
        }

        warehouse.IsActive = dto.IsActive;
        await _dbContext.SaveChangesAsync(ct);

        return ServiceResult<WarehouseDto>.Success(MapToDto(warehouse, _language.IsEnglish), statusCode: 200);
    }

    public async Task<ServiceResult<bool>> DeleteWarehouseAsync(int warehouseId, CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<bool>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var warehouse = await _dbContext.Warehouses
            .FirstOrDefaultAsync(w => w.WarehouseId == warehouseId, ct);

        if (warehouse is null)
        {
            return ServiceResult<bool>.Failure(
                $"Warehouse {warehouseId} was not found.",
                statusCode: 404);
        }

        var hasBalances = await _dbContext.StockBalances
            .AsNoTracking()
            .AnyAsync(sb => sb.WarehouseId == warehouseId, ct);

        var hasReferences = hasBalances || await _dbContext.StockMovements
            .AsNoTracking()
            .AnyAsync(sm => sm.FromWarehouseId == warehouseId || sm.ToWarehouseId == warehouseId, ct);

        if (hasReferences)
        {
            return ServiceResult<bool>.Failure(
                "Warehouse is referenced by stock or purchasing records; deactivate it instead.",
                statusCode: 409);
        }

        _dbContext.Warehouses.Remove(warehouse);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsForeignKeyViolation(ex))
        {
            return ServiceResult<bool>.Failure(
                "Warehouse is referenced by stock or purchasing records; deactivate it instead.",
                statusCode: 409);
        }

        return ServiceResult<bool>.Success(true, statusCode: 204);
    }

    // english = true means the request asked for English ("X-Language: en").
    // Same DTO shape; only the value of Name/Location changes, with a fallback to the Arabic one.
    private static IQueryable<WarehouseDto> ProjectToDto(IQueryable<Warehouse> query, bool english) =>
        query.Select(w => new WarehouseDto
        {
            WarehouseId = w.WarehouseId,
            Name = english && !string.IsNullOrEmpty(w.NameEn) ? w.NameEn : w.Name,
            Location = english && !string.IsNullOrEmpty(w.LocationEn) ? w.LocationEn : w.Location,
            IsActive = w.IsActive,
            CreatedAt = w.CreatedAt
        });

    private static WarehouseDto MapToDto(Warehouse warehouse, bool english) => new()
    {
        WarehouseId = warehouse.WarehouseId,
        Name = NameLocalizer.Resolve(warehouse.Name, warehouse.NameEn, english),
        Location = string.IsNullOrWhiteSpace(warehouse.Location) && string.IsNullOrWhiteSpace(warehouse.LocationEn)
            ? null
            : NameLocalizer.Resolve(warehouse.Location, warehouse.LocationEn, english),
        IsActive = warehouse.IsActive,
        CreatedAt = warehouse.CreatedAt
    };
}
