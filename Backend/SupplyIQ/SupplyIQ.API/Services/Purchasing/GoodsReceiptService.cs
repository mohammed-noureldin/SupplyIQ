using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.GoodsReceipts;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Entities.Purchasing;
using SupplyIQ.API.Entities.Purchasing.Enums;
using SupplyIQ.API.Localization;

namespace SupplyIQ.API.Services;

/// <summary>
/// Records supplier deliveries against purchase orders.
/// Stock changes are delegated exclusively to IStockService and committed atomically
/// with the receipt and purchase-order quantity/status updates.
/// </summary>
public class GoodsReceiptService : IGoodsReceiptService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly IStockService _stockService;
    private readonly ILanguageContext _language;

    public GoodsReceiptService(
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        IStockService stockService,
        ILanguageContext language)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _stockService = stockService;
        _language = language;
    }

    // =========================================================
    // 1. GET GOODS RECEIPTS
    // =========================================================

    public async Task<ServiceResult<PagedResult<GoodsReceiptDto>>> GetGoodsReceiptsAsync(
        int? purchaseOrderId = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<GoodsReceiptDto>>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        if (purchaseOrderId.HasValue && purchaseOrderId.Value <= 0)
        {
            return ServiceResult<PagedResult<GoodsReceiptDto>>.Failure(
                "Purchase order ID must be a positive value.",
                statusCode: 400);
        }

        var (normalizedPage, normalizedPageSize) =
            ServiceHelpers.NormalizePagination(page, pageSize);

        var query = BuildDetailsQuery()
            .Where(gr => gr.CompanyId == companyId.Value);

        if (purchaseOrderId.HasValue)
        {
            query = query.Where(gr => gr.PurchaseOrderId == purchaseOrderId.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var receipts = await query
            .OrderByDescending(gr => gr.ReceivedAt)
            .ThenByDescending(gr => gr.GoodsReceiptId)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        var result = new PagedResult<GoodsReceiptDto>
        {
            Items = receipts.Select(receipt => MapToDto(receipt, _language.IsEnglish)).ToList(),
            Page = normalizedPage,
            PageSize = normalizedPageSize,
            TotalCount = totalCount
        };

        return ServiceResult<PagedResult<GoodsReceiptDto>>.Success(result);
    }

    // =========================================================
    // 2. GET GOODS RECEIPT BY ID
    // =========================================================

    public async Task<ServiceResult<GoodsReceiptDto>> GetGoodsReceiptByIdAsync(
        int goodsReceiptId,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        if (goodsReceiptId <= 0)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Goods receipt ID must be a positive value.",
                statusCode: 400);
        }

        var receipt = await BuildDetailsQuery()
            .FirstOrDefaultAsync(
                gr => gr.GoodsReceiptId == goodsReceiptId
                   && gr.CompanyId == companyId.Value,
                ct);

        if (receipt is null)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Goods receipt was not found.",
                statusCode: 404);
        }

        return ServiceResult<GoodsReceiptDto>.Success(MapToDto(receipt, _language.IsEnglish));
    }

    // =========================================================
    // 3. CREATE A RECEIPT AND UPDATE STOCK / PURCHASE ORDER
    // =========================================================

    public async Task<ServiceResult<GoodsReceiptDto>> CreateGoodsReceiptAsync(
        CreateGoodsReceiptDto dto,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        var userId = _tenantProvider.GetUserId();

        if (!companyId.HasValue || !userId.HasValue)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Tenant context or user identity is missing from authentication token.",
                statusCode: 401);
        }

        if (dto is null)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Request body is required.",
                statusCode: 400);
        }

        if (dto.PurchaseOrderId <= 0)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Purchase order ID must be a positive value.",
                statusCode: 400);
        }

        if (dto.Items is null || dto.Items.Count == 0)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "At least one purchase-order item must be received.",
                statusCode: 400);
        }

        var notes = ServiceHelpers.NormalizeOptionalText(dto.Notes);
        if (notes is not null && notes.Length > 300)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Notes cannot exceed 300 characters.",
                statusCode: 400);
        }

        if (dto.Items.Any(item =>
                item is null
                || item.PurchaseOrderItemId <= 0
                || item.ReceivedQty <= 0
                || item.DamagedQty < 0
                || item.DamagedQty > item.ReceivedQty))
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Each line requires a valid purchase-order item, ReceivedQty greater than zero, and DamagedQty between zero and ReceivedQty.",
                statusCode: 400);
        }

        if (dto.Items
            .GroupBy(item => item.PurchaseOrderItemId)
            .Any(group => group.Count() > 1))
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "The same purchase-order item cannot appear more than once in one receipt.",
                statusCode: 400);
        }

        // Tracked order and lines are required because their cumulative quantities and status are updated.
        // Explicit CompanyId scoping is retained in addition to the global tenant query filter.
        var order = await _dbContext.Set<PurchaseOrder>()
            .Include(po => po.Items)
                .ThenInclude(item => item.Product)
            .FirstOrDefaultAsync(
                po => po.PurchaseOrderId == dto.PurchaseOrderId
                   && po.CompanyId == companyId.Value,
                ct);

        if (order is null)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Purchase order was not found.",
                statusCode: 404);
        }

        if (order.Status != PurchaseOrderStatus.Sent
            && order.Status != PurchaseOrderStatus.PartiallyReceived)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "Only Sent or PartiallyReceived purchase orders can receive goods.",
                statusCode: 409);
        }

        if (order.Items.Count == 0)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "The purchase order has no items to receive.",
                statusCode: 409);
        }

        // Validate the destination even if every delivered unit is damaged and no IN movement is needed.
        var warehouse = await _dbContext.Set<Warehouse>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                wh => wh.WarehouseId == order.WarehouseId
                   && wh.CompanyId == companyId.Value,
                ct);

        if (warehouse is null)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "The purchase order's destination warehouse was not found in this company.",
                statusCode: 404);
        }

        if (!warehouse.IsActive)
        {
            return ServiceResult<GoodsReceiptDto>.Failure(
                "The purchase order's destination warehouse is inactive.",
                statusCode: 400);
        }

        var orderItemsById = order.Items.ToDictionary(item => item.PurchaseOrderItemId);

        // Validate all requested lines before changing any tracked entity or stock balance.
        foreach (var requestedLine in dto.Items)
        {
            if (!orderItemsById.TryGetValue(
                    requestedLine.PurchaseOrderItemId,
                    out var orderItem))
            {
                // A line from another order or tenant is deliberately indistinguishable from a missing line.
                return ServiceResult<GoodsReceiptDto>.Failure(
                    $"Purchase-order item {requestedLine.PurchaseOrderItemId} was not found in this order.",
                    statusCode: 404);
            }

            if (orderItem.Product is null
                || orderItem.Product.CompanyId != companyId.Value)
            {
                return ServiceResult<GoodsReceiptDto>.Failure(
                    "A product linked to this purchase order was not found in this company.",
                    statusCode: 404);
            }

            if (!orderItem.Product.IsActive)
            {
                return ServiceResult<GoodsReceiptDto>.Failure(
                    $"Product '{orderItem.Product.Name}' is inactive and cannot be received into stock.",
                    statusCode: 400);
            }

            var remainingQty = orderItem.OrderedQty - orderItem.ReceivedQty;
            if (remainingQty <= 0)
            {
                return ServiceResult<GoodsReceiptDto>.Failure(
                    $"Purchase-order item {orderItem.PurchaseOrderItemId} has no remaining quantity to receive.",
                    statusCode: 409);
            }

            if (requestedLine.ReceivedQty > remainingQty)
            {
                return ServiceResult<GoodsReceiptDto>.Failure(
                    $"Received quantity for purchase-order item {orderItem.PurchaseOrderItemId} exceeds the remaining quantity ({remainingQty}).",
                    statusCode: 409);
            }
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);

        var receipt = new GoodsReceipt
        {
            PurchaseOrderId = order.PurchaseOrderId,
            ReceivedByUserId = userId.Value,
            ReceivedAt = DateTime.UtcNow,
            Notes = notes
        };

        _dbContext.Set<GoodsReceipt>().Add(receipt);

        try
        {
            foreach (var requestedLine in dto.Items)
            {
                var orderItem = orderItemsById[requestedLine.PurchaseOrderItemId];

                var receiptItem = new GoodsReceiptItem
                {
                    PurchaseOrderItemId = orderItem.PurchaseOrderItemId,
                    PurchaseOrderItem = orderItem,
                    ReceivedQty = requestedLine.ReceivedQty,
                    DamagedQty = requestedLine.DamagedQty
                };

                receipt.Items.Add(receiptItem);

                // The ordered quantity includes damaged units. Only usable units increase stock.
                orderItem.ReceivedQty += requestedLine.ReceivedQty;
                orderItem.DamagedQty += requestedLine.DamagedQty;

                var usableQty = requestedLine.ReceivedQty - requestedLine.DamagedQty;
                if (usableQty > 0)
                {
                    var movementResult = await _stockService.RecordInAsync(
                        productId: orderItem.ProductId,
                        warehouseId: order.WarehouseId,
                        quantity: usableQty,
                        reason: $"Goods receipt for purchase order #{order.PurchaseOrderId}",
                        ct: ct);

                    if (!movementResult.Succeeded || movementResult.Data is null)
                    {
                        await transaction.RollbackAsync(CancellationToken.None);
                        return ServiceResult<GoodsReceiptDto>.Failure(
                            movementResult.ErrorMessage ?? "The stock movement could not be recorded.",
                            statusCode: movementResult.StatusCode == 0 ? 400 : movementResult.StatusCode,
                            errors: movementResult.Errors);
                    }

                    // IMPORTANT: link through the navigation. MovementId is still 0 until SaveChangesAsync.
                    receiptItem.StockMovement = movementResult.Data;
                }
                // If all units on this line are damaged, StockMovementId remains NULL by design.
            }

            var isFullyReceived = order.Items.All(
                item => item.ReceivedQty == item.OrderedQty);

            order.Status = isFullyReceived
                ? PurchaseOrderStatus.FullyReceived
                : PurchaseOrderStatus.PartiallyReceived;

            if (isFullyReceived)
            {
                order.ActualDeliveryDate = DateOnly.FromDateTime(DateTime.UtcNow);
                _dbContext.Entry(order)
                    .Property(po => po.ActualDeliveryDate)
                    .IsModified = true;
            }

            // Force a header UPDATE even when the status remains PartiallyReceived.
            // The PurchaseOrder RowVersion then serializes concurrent receipts for this order.
            _dbContext.Entry(order)
                .Property(po => po.Status)
                .IsModified = true;

            // One SaveChanges inside one transaction: receipt, receipt lines, stock movements,
            // stock balances, cumulative PO quantities, and PO status either all commit or all roll back.
            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return ServiceResult<GoodsReceiptDto>.Failure(
                "The purchase order or stock balance changed during receiving. Reload the order and retry the receipt.",
                statusCode: 409);
        }
        catch (DbUpdateException ex) when (
            ServiceHelpers.IsUniqueConstraintViolation(ex)
            || ServiceHelpers.IsForeignKeyViolation(ex))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return ServiceResult<GoodsReceiptDto>.Failure(
                "The receipt could not be saved because a related record changed or a duplicate stock balance was created concurrently. Reload the order and retry.",
                statusCode: 409);
        }

        return await GetGoodsReceiptByIdAsync(receipt.GoodsReceiptId, ct);
    }

    // =========================================================
    // PRIVATE QUERY + DTO MAPPING
    // =========================================================

    private IQueryable<GoodsReceipt> BuildDetailsQuery()
    {
        return _dbContext.Set<GoodsReceipt>()
            .AsNoTracking()
            .AsSplitQuery()
            .Include(gr => gr.PurchaseOrder)
                .ThenInclude(po => po.Supplier)
            .Include(gr => gr.PurchaseOrder)
                .ThenInclude(po => po.Warehouse)
            .Include(gr => gr.ReceivedByUser)
            .Include(gr => gr.Items)
                .ThenInclude(item => item.PurchaseOrderItem)
                    .ThenInclude(orderItem => orderItem.Product)
            .Include(gr => gr.Items)
                .ThenInclude(item => item.StockMovement);
    }

    private static GoodsReceiptDto MapToDto(GoodsReceipt receipt, bool english)
    {
        var items = receipt.Items
            .OrderBy(item => item.GoodsReceiptItemId)
            .Select(item =>
            {
                var orderItem = item.PurchaseOrderItem;
                var product = orderItem?.Product;

                return new GoodsReceiptItemDto
                {
                    GoodsReceiptItemId = item.GoodsReceiptItemId,
                    PurchaseOrderItemId = item.PurchaseOrderItemId,
                    ProductId = orderItem?.ProductId ?? 0,
                    ProductCode = product?.Code ?? string.Empty,
                    ProductName = NameLocalizer.Resolve(product?.Name, product?.NameEn, english),
                    Unit = NameLocalizer.Resolve(product?.Unit, product?.UnitEn, english),

                    OrderedQty = orderItem?.OrderedQty ?? 0,
                    ReceivedQty = item.ReceivedQty,
                    DamagedQty = item.DamagedQty,
                    UsableReceivedQty = item.ReceivedQty - item.DamagedQty,

                    CumulativeReceivedQty = orderItem?.ReceivedQty ?? 0,
                    CumulativeDamagedQty = orderItem?.DamagedQty ?? 0,
                    RemainingQty = orderItem is null
                        ? 0
                        : orderItem.OrderedQty - orderItem.ReceivedQty,

                    UnitCost = orderItem?.UnitCost ?? 0,
                    StockMovementId = item.StockMovementId,
                    StockMovementQuantity = item.StockMovement?.Quantity
                };
            })
            .ToList();

        return new GoodsReceiptDto
        {
            GoodsReceiptId = receipt.GoodsReceiptId,
            PurchaseOrderId = receipt.PurchaseOrderId,
            PurchaseOrderStatus = receipt.PurchaseOrder?.Status.ToString() ?? string.Empty,

            SupplierId = receipt.PurchaseOrder?.SupplierId ?? 0,
            SupplierName = NameLocalizer.Resolve(
                receipt.PurchaseOrder?.Supplier?.Name,
                receipt.PurchaseOrder?.Supplier?.NameEn,
                english),

            WarehouseId = receipt.PurchaseOrder?.WarehouseId ?? 0,
            WarehouseName = NameLocalizer.Resolve(
                receipt.PurchaseOrder?.Warehouse?.Name,
                receipt.PurchaseOrder?.Warehouse?.NameEn,
                english),

            ReceivedByUserId = receipt.ReceivedByUserId,
            ReceivedByUserName = receipt.ReceivedByUser?.FullName ?? string.Empty,
            ReceivedAt = receipt.ReceivedAt,
            Notes = receipt.Notes,

            ItemsCount = items.Count,
            TotalReceivedQuantity = items.Sum(item => item.ReceivedQty),
            TotalDamagedQuantity = items.Sum(item => item.DamagedQty),
            TotalUsableQuantity = items.Sum(item => item.UsableReceivedQty),
            Items = items
        };
    }
}
