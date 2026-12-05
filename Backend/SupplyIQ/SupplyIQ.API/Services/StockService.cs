using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Entities.Enums;

namespace SupplyIQ.API.Services;

/// <summary>
/// Implements atomic inventory movement preparation (<c>IN</c>, <c>OUT</c>, <c>TRANSFER</c>)
/// updating <see cref="StockBalance"/> and staging <see cref="StockMovement"/> rows without committing.
/// </summary>
public class StockService : IStockService
{
    private const int MaxReasonLength = 200;

    private readonly AppDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;

    public StockService(AppDbContext dbContext, ITenantProvider tenantProvider)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
    }

    public async Task<ServiceResult<StockMovement>> RecordInAsync(
        int productId,
        int warehouseId,
        int quantity,
        string? reason = null,
        CancellationToken ct = default)
    {
        var contextCheck = ValidateCallerAndInputs(quantity, reason, out var companyId, out var userId, out var normalizedReason);
        if (contextCheck is not null)
        {
            return contextCheck;
        }

        var productError = await ValidateActiveProductAsync(companyId, productId, ct);
        if (productError is not null)
        {
            return productError;
        }

        var warehouseError = await ValidateActiveWarehouseAsync(companyId, warehouseId, ct);
        if (warehouseError is not null)
        {
            return warehouseError;
        }

        var now = DateTime.UtcNow;
        var balance = await GetOrCreateBalanceAsync(companyId, productId, warehouseId, now, ct);
        balance.QuantityOnHand += quantity;
        balance.LastUpdated = now;

        var movement = CreateMovement(
            companyId: companyId,
            userId: userId,
            productId: productId,
            movementType: MovementType.IN,
            quantity: quantity,
            fromWarehouseId: null,
            toWarehouseId: warehouseId,
            reason: normalizedReason,
            movementDate: now);

        _dbContext.StockMovements.Add(movement);
        return ServiceResult<StockMovement>.Success(movement);
    }

    public async Task<ServiceResult<StockMovement>> RecordOutAsync(
        int productId,
        int warehouseId,
        int quantity,
        string? reason = null,
        CancellationToken ct = default)
    {
        var contextCheck = ValidateCallerAndInputs(quantity, reason, out var companyId, out var userId, out var normalizedReason);
        if (contextCheck is not null)
        {
            return contextCheck;
        }

        var productError = await ValidateActiveProductAsync(companyId, productId, ct);
        if (productError is not null)
        {
            return productError;
        }

        var warehouseError = await ValidateActiveWarehouseAsync(companyId, warehouseId, ct);
        if (warehouseError is not null)
        {
            return warehouseError;
        }

        var balance = await FindBalanceAsync(companyId, productId, warehouseId, ct);
        if (balance is null || balance.QuantityOnHand < quantity)
        {
            return ServiceResult<StockMovement>.Failure(
                "Insufficient stock in the specified warehouse.",
                statusCode: 400);
        }

        var now = DateTime.UtcNow;
        balance.QuantityOnHand -= quantity;
        balance.LastUpdated = now;

        var movement = CreateMovement(
            companyId: companyId,
            userId: userId,
            productId: productId,
            movementType: MovementType.OUT,
            quantity: quantity,
            fromWarehouseId: warehouseId,
            toWarehouseId: null,
            reason: normalizedReason,
            movementDate: now);

        _dbContext.StockMovements.Add(movement);
        return ServiceResult<StockMovement>.Success(movement);
    }

    public async Task<ServiceResult<StockMovement>> RecordTransferAsync(
        int productId,
        int fromWarehouseId,
        int toWarehouseId,
        int quantity,
        string? reason = null,
        CancellationToken ct = default)
    {
        var contextCheck = ValidateCallerAndInputs(quantity, reason, out var companyId, out var userId, out var normalizedReason);
        if (contextCheck is not null)
        {
            return contextCheck;
        }

        if (fromWarehouseId == toWarehouseId)
        {
            return ServiceResult<StockMovement>.Failure(
                "Source and destination warehouses must be different.",
                statusCode: 400);
        }

        var productError = await ValidateActiveProductAsync(companyId, productId, ct);
        if (productError is not null)
        {
            return productError;
        }

        var sourceError = await ValidateActiveWarehouseAsync(companyId, fromWarehouseId, ct);
        if (sourceError is not null)
        {
            return sourceError;
        }

        var destinationError = await ValidateActiveWarehouseAsync(companyId, toWarehouseId, ct);
        if (destinationError is not null)
        {
            return destinationError;
        }

        var sourceBalance = await FindBalanceAsync(companyId, productId, fromWarehouseId, ct);
        if (sourceBalance is null || sourceBalance.QuantityOnHand < quantity)
        {
            return ServiceResult<StockMovement>.Failure(
                "Insufficient stock in the specified warehouse.",
                statusCode: 400);
        }

        var now = DateTime.UtcNow;
        sourceBalance.QuantityOnHand -= quantity;
        sourceBalance.LastUpdated = now;

        var destinationBalance = await GetOrCreateBalanceAsync(companyId, productId, toWarehouseId, now, ct);
        destinationBalance.QuantityOnHand += quantity;
        destinationBalance.LastUpdated = now;

        var movement = CreateMovement(
            companyId: companyId,
            userId: userId,
            productId: productId,
            movementType: MovementType.TRANSFER,
            quantity: quantity,
            fromWarehouseId: fromWarehouseId,
            toWarehouseId: toWarehouseId,
            reason: normalizedReason,
            movementDate: now);

        _dbContext.StockMovements.Add(movement);
        return ServiceResult<StockMovement>.Success(movement);
    }

    private ServiceResult<StockMovement>? ValidateCallerAndInputs(
        int quantity,
        string? reason,
        out int companyId,
        out int userId,
        out string? normalizedReason)
    {
        normalizedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();

        var maybeCompanyId = _tenantProvider.GetCompanyId();
        var maybeUserId = _tenantProvider.GetUserId();

        if (!maybeCompanyId.HasValue || !maybeUserId.HasValue)
        {
            companyId = 0;
            userId = 0;
            return ServiceResult<StockMovement>.Failure(
                "Tenant context or user identity is missing from authentication token.",
                statusCode: 401);
        }

        companyId = maybeCompanyId.Value;
        userId = maybeUserId.Value;

        if (quantity <= 0)
        {
            return ServiceResult<StockMovement>.Failure(
                "Quantity must be greater than zero.",
                statusCode: 400);
        }

        if (normalizedReason is not null && normalizedReason.Length > MaxReasonLength)
        {
            return ServiceResult<StockMovement>.Failure(
                $"Reason cannot exceed {MaxReasonLength} characters.",
                statusCode: 400);
        }

        return null;
    }

    private async Task<ServiceResult<StockMovement>?> ValidateActiveProductAsync(
        int companyId,
        int productId,
        CancellationToken ct)
    {
        var product = await _dbContext.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.ProductId == productId && p.CompanyId == companyId, ct);

        if (product is null)
        {
            return ServiceResult<StockMovement>.Failure(
                $"Product {productId} was not found.",
                statusCode: 404);
        }

        if (!product.IsActive)
        {
            return ServiceResult<StockMovement>.Failure(
                $"Product '{product.Name}' is inactive.",
                statusCode: 400);
        }

        return null;
    }

    private async Task<ServiceResult<StockMovement>?> ValidateActiveWarehouseAsync(
        int companyId,
        int warehouseId,
        CancellationToken ct)
    {
        var warehouse = await _dbContext.Warehouses
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.WarehouseId == warehouseId && w.CompanyId == companyId, ct);

        if (warehouse is null)
        {
            return ServiceResult<StockMovement>.Failure(
                $"Warehouse {warehouseId} was not found.",
                statusCode: 404);
        }

        if (!warehouse.IsActive)
        {
            return ServiceResult<StockMovement>.Failure(
                $"Warehouse '{warehouse.Name}' is inactive.",
                statusCode: 400);
        }

        return null;
    }

    private async Task<StockBalance?> FindBalanceAsync(
        int companyId,
        int productId,
        int warehouseId,
        CancellationToken ct)
    {
        var local = _dbContext.StockBalances.Local.FirstOrDefault(b =>
            b.CompanyId == companyId &&
            b.ProductId == productId &&
            b.WarehouseId == warehouseId);

        if (local is not null)
        {
            return local;
        }

        return await _dbContext.StockBalances.FirstOrDefaultAsync(
            b => b.CompanyId == companyId &&
                 b.ProductId == productId &&
                 b.WarehouseId == warehouseId,
            ct);
    }

    private async Task<StockBalance> GetOrCreateBalanceAsync(
        int companyId,
        int productId,
        int warehouseId,
        DateTime now,
        CancellationToken ct)
    {
        var existing = await FindBalanceAsync(companyId, productId, warehouseId, ct);
        if (existing is not null)
        {
            return existing;
        }

        // Explicitly stamp CompanyId now so subsequent .Local lookups in the same unit of work
        // find this staged row before SaveChangesAsync runs.
        var created = new StockBalance
        {
            CompanyId = companyId,
            ProductId = productId,
            WarehouseId = warehouseId,
            QuantityOnHand = 0,
            LastUpdated = now
        };

        _dbContext.StockBalances.Add(created);
        return created;
    }

    private static StockMovement CreateMovement(
        int companyId,
        int userId,
        int productId,
        MovementType movementType,
        int quantity,
        int? fromWarehouseId,
        int? toWarehouseId,
        string? reason,
        DateTime movementDate) => new()
    {
        CompanyId = companyId,
        ProductId = productId,
        MovementType = movementType,
        Quantity = quantity,
        FromWarehouseId = fromWarehouseId,
        ToWarehouseId = toWarehouseId,
        Reason = reason,
        CreatedByUserId = userId,
        MovementDate = movementDate
    };
}
