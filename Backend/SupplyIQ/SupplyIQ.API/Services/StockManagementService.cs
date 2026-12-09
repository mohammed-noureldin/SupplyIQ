using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.Stock;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Entities.Enums;
using SupplyIQ.API.Localization;

namespace SupplyIQ.API.Services;

public class StockManagementService : IStockManagementService
{
    private readonly AppDbContext _dbContext;
    private readonly IStockService _stockService;
    private readonly ITenantProvider _tenantProvider;
    private readonly ILanguageContext _language;

    public StockManagementService(
        AppDbContext dbContext,
        IStockService stockService,
        ITenantProvider tenantProvider,
        ILanguageContext language)
    {
        _dbContext = dbContext;
        _stockService = stockService;
        _tenantProvider = tenantProvider;
        _language = language;
    }

    public async Task<ServiceResult<PagedResult<StockBalanceDto>>> GetBalancesAsync(
        int? productId = null,
        int? warehouseId = null,
        bool? lowStockOnly = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<StockBalanceDto>>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        // الاسم بيتحدد على مستوى قاعدة البيانات حسب اللغة المطلوبة (CASE WHEN).
        var english = _language.IsEnglish;

        var query = _dbContext.StockBalances
            .AsNoTracking()
            .Select(sb => new
            {
                sb.StockBalanceId,
                sb.ProductId,
                ProductCode = sb.Product.Code,
                ProductName = english && !string.IsNullOrEmpty(sb.Product.NameEn) ? sb.Product.NameEn : sb.Product.Name,
                sb.Product.MinStockLevel,
                ProductIsActive = sb.Product.IsActive,
                sb.WarehouseId,
                WarehouseName = english && !string.IsNullOrEmpty(sb.Warehouse.NameEn) ? sb.Warehouse.NameEn : sb.Warehouse.Name,
                sb.QuantityOnHand,
                TotalProductQuantity = _dbContext.StockBalances
                    .Where(all => all.ProductId == sb.ProductId)
                    .Select(all => (int?)all.QuantityOnHand)
                    .Sum() ?? 0,
                sb.LastUpdated
            });

        if (productId.HasValue)
        {
            query = query.Where(x => x.ProductId == productId.Value);
        }

        if (warehouseId.HasValue)
        {
            query = query.Where(x => x.WarehouseId == warehouseId.Value);
        }

        if (lowStockOnly == true)
        {
            query = query.Where(x =>
                x.ProductIsActive &&
                x.MinStockLevel > 0 &&
                x.TotalProductQuantity <= x.MinStockLevel);
        }

        var projected = query
            .OrderBy(x => x.ProductName)
            .ThenBy(x => x.WarehouseName)
            .ThenBy(x => x.StockBalanceId)
            .Select(x => new StockBalanceDto
            {
                ProductId = x.ProductId,
                ProductCode = x.ProductCode,
                ProductName = x.ProductName,
                MinStockLevel = x.MinStockLevel,
                WarehouseId = x.WarehouseId,
                WarehouseName = x.WarehouseName,
                QuantityOnHand = x.QuantityOnHand,
                TotalProductQuantity = x.TotalProductQuantity,
                IsLowStock = x.ProductIsActive && x.MinStockLevel > 0 && x.TotalProductQuantity <= x.MinStockLevel,
                LastUpdated = x.LastUpdated
            });

        var result = await ServiceHelpers.ToPagedResultAsync(projected, page, pageSize, ct);
        return ServiceResult<PagedResult<StockBalanceDto>>.Success(result, statusCode: 200);
    }

    public async Task<ServiceResult<PagedResult<LowStockProductDto>>> GetLowStockProductsAsync(
        string? search = null,
        int? categoryId = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<LowStockProductDto>>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var english = _language.IsEnglish;

        var query = _dbContext.Products
            .AsNoTracking()
            .Where(p => p.IsActive && p.MinStockLevel > 0);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p =>
                p.Name.Contains(term) ||
                (p.NameEn != null && p.NameEn.Contains(term)) ||
                p.Code.Contains(term));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
        }

        var projected = query
            .Select(p => new LowStockProductDto
            {
                ProductId = p.ProductId,
                ProductCode = p.Code,
                ProductName = english && !string.IsNullOrEmpty(p.NameEn) ? p.NameEn : p.Name,
                MinStockLevel = p.MinStockLevel,
                TotalQuantityOnHand = p.StockBalances
                    .Select(sb => (int?)sb.QuantityOnHand)
                    .Sum() ?? 0,
                WarehouseCount = p.StockBalances.Count()
            })
            .Where(x => x.TotalQuantityOnHand <= x.MinStockLevel)
            .OrderBy(x => x.TotalQuantityOnHand)
            .ThenBy(x => x.ProductName)
            .ThenBy(x => x.ProductId);

        var result = await ServiceHelpers.ToPagedResultAsync(projected, page, pageSize, ct);
        return ServiceResult<PagedResult<LowStockProductDto>>.Success(result, statusCode: 200);
    }

    public async Task<ServiceResult<PagedResult<StockMovementDto>>> GetMovementsAsync(
        int? productId = null,
        int? warehouseId = null,
        string? movementType = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<StockMovementDto>>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        MovementType? parsedType = null;
        if (!string.IsNullOrWhiteSpace(movementType))
        {
            var trimmed = movementType.Trim();
            var matchedName = Enum.GetNames<MovementType>()
                .FirstOrDefault(n => string.Equals(n, trimmed, StringComparison.OrdinalIgnoreCase));

            if (matchedName is null)
            {
                return ServiceResult<PagedResult<StockMovementDto>>.Failure(
                    $"Invalid movementType '{movementType}'. Allowed values: IN, OUT, TRANSFER.",
                    statusCode: 400);
            }

            parsedType = Enum.Parse<MovementType>(matchedName);
        }

        var query = _dbContext.StockMovements.AsNoTracking();

        if (productId.HasValue)
        {
            query = query.Where(m => m.ProductId == productId.Value);
        }

        if (warehouseId.HasValue)
        {
            query = query.Where(m =>
                m.FromWarehouseId == warehouseId.Value ||
                m.ToWarehouseId == warehouseId.Value);
        }

        if (parsedType.HasValue)
        {
            query = query.Where(m => m.MovementType == parsedType.Value);
        }

        if (fromDate.HasValue)
        {
            query = query.Where(m => m.MovementDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            if (toDate.Value.TimeOfDay == TimeSpan.Zero)
            {
                var exclusiveUpperBound = toDate.Value.Date.AddDays(1);
                query = query.Where(m => m.MovementDate < exclusiveUpperBound);
            }
            else
            {
                query = query.Where(m => m.MovementDate <= toDate.Value);
            }
        }

        var projected = ProjectMovementsToDto(
            query
                .OrderByDescending(m => m.MovementDate)
                .ThenByDescending(m => m.MovementId),
            _language.IsEnglish);

        var result = await ServiceHelpers.ToPagedResultAsync(projected, page, pageSize, ct);
        return ServiceResult<PagedResult<StockMovementDto>>.Success(result, statusCode: 200);
    }

    public async Task<ServiceResult<StockMovementDto>> RecordInAsync(
        RecordStockInDto dto,
        CancellationToken ct = default)
    {
        var result = await _stockService.RecordInAsync(dto.ProductId, dto.WarehouseId, dto.Quantity, dto.Reason, ct);
        return await CommitAndMapMovementAsync(result, ct);
    }

    public async Task<ServiceResult<StockMovementDto>> RecordOutAsync(
        RecordStockOutDto dto,
        CancellationToken ct = default)
    {
        var result = await _stockService.RecordOutAsync(dto.ProductId, dto.WarehouseId, dto.Quantity, dto.Reason, ct);
        return await CommitAndMapMovementAsync(result, ct);
    }

    public async Task<ServiceResult<StockMovementDto>> RecordTransferAsync(
        RecordStockTransferDto dto,
        CancellationToken ct = default)
    {
        var result = await _stockService.RecordTransferAsync(
            dto.ProductId,
            dto.FromWarehouseId,
            dto.ToWarehouseId,
            dto.Quantity,
            dto.Reason,
            ct);

        return await CommitAndMapMovementAsync(result, ct);
    }

    private async Task<ServiceResult<StockMovementDto>> CommitAndMapMovementAsync(
        ServiceResult<StockMovement> stockResult,
        CancellationToken ct)
    {
        if (!stockResult.Succeeded || stockResult.Data is null)
        {
            return ServiceResult<StockMovementDto>.Failure(
                stockResult.ErrorMessage ?? "Failed to record stock movement.",
                stockResult.StatusCode,
                stockResult.Errors);
        }

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<StockMovementDto>.Failure(
                "Stock balance was modified concurrently. Please retry.",
                statusCode: 409);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<StockMovementDto>.Failure(
                "Concurrent stock initialization detected. Please retry.",
                statusCode: 409);
        }

        var movementDto = await ProjectMovementsToDto(
            _dbContext.StockMovements
                .AsNoTracking()
                .Where(m => m.MovementId == stockResult.Data.MovementId),
            _language.IsEnglish)
            .FirstAsync(ct);

        return ServiceResult<StockMovementDto>.Success(movementDto, statusCode: 201);
    }

    // english = true means the request asked for English ("X-Language: en"); the ternaries
    // are translated to SQL, so product and warehouse names follow the request language.
    private static IQueryable<StockMovementDto> ProjectMovementsToDto(
        IQueryable<StockMovement> query,
        bool english) =>
        query.Select(m => new StockMovementDto
        {
            MovementId = m.MovementId,
            ProductId = m.ProductId,
            ProductCode = m.Product.Code,
            ProductName = english && !string.IsNullOrEmpty(m.Product.NameEn) ? m.Product.NameEn : m.Product.Name,
            FromWarehouseId = m.FromWarehouseId,
            FromWarehouseName = m.FromWarehouse == null
                ? null
                : english && !string.IsNullOrEmpty(m.FromWarehouse.NameEn) ? m.FromWarehouse.NameEn : m.FromWarehouse.Name,
            ToWarehouseId = m.ToWarehouseId,
            ToWarehouseName = m.ToWarehouse == null
                ? null
                : english && !string.IsNullOrEmpty(m.ToWarehouse.NameEn) ? m.ToWarehouse.NameEn : m.ToWarehouse.Name,
            MovementType = m.MovementType.ToString(),
            Quantity = m.Quantity,
            MovementDate = m.MovementDate,
            Reason = m.Reason,
            CreatedByUserId = m.CreatedByUserId,
            CreatedByUserName = m.CreatedByUser.FullName
        });
}
