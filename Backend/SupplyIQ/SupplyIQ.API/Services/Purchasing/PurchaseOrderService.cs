using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.PurchaseOrders;
using SupplyIQ.API.Entities.Purchasing;
using SupplyIQ.API.Entities.Purchasing.Enums;
using SupplyIQ.API.Localization;

namespace SupplyIQ.API.Services;

/// <summary>
/// Read and cancellation operations for purchase orders.
/// Orders themselves are created by PurchaseRequestService / RecommendationService.
/// Receiving operations will update the order lifecycle in GoodsReceiptService.
/// </summary>
public class PurchaseOrderService : IPurchaseOrderService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly ILanguageContext _language;

    public PurchaseOrderService(
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        ILanguageContext language)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _language = language;
    }

    // =========================================================
    // 1. GET PURCHASE ORDERS
    // =========================================================

    public async Task<ServiceResult<PagedResult<PurchaseOrderDto>>>
        GetPurchaseOrdersAsync(
            string? status = null,
            int? supplierId = null,
            int? warehouseId = null,
            string? search = null,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<PurchaseOrderDto>>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        if (supplierId.HasValue && supplierId.Value <= 0)
        {
            return ServiceResult<PagedResult<PurchaseOrderDto>>.Failure(
                "Supplier ID must be a positive value.",
                statusCode: 400);
        }

        if (warehouseId.HasValue && warehouseId.Value <= 0)
        {
            return ServiceResult<PagedResult<PurchaseOrderDto>>.Failure(
                "Warehouse ID must be a positive value.",
                statusCode: 400);
        }

        PurchaseOrderStatus? parsedStatus = null;

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<PurchaseOrderStatus>(
                    status.Trim(),
                    ignoreCase: true,
                    out var parsed)
                || !Enum.IsDefined(typeof(PurchaseOrderStatus), parsed))
            {
                return ServiceResult<PagedResult<PurchaseOrderDto>>.Failure(
                    "Invalid purchase order status.",
                    statusCode: 400);
            }

            parsedStatus = parsed;
        }

        var (normalizedPage, normalizedPageSize) =
            ServiceHelpers.NormalizePagination(page, pageSize);

        // CompanyId is stated explicitly even though ITenantEntity also applies
        // the global tenant query filter. Never use IgnoreQueryFilters here.
        var query = BuildDetailsQuery()
            .Where(po => po.CompanyId == companyId.Value);

        if (parsedStatus.HasValue)
        {
            query = query.Where(po => po.Status == parsedStatus.Value);
        }

        if (supplierId.HasValue)
        {
            query = query.Where(po => po.SupplierId == supplierId.Value);
        }

        if (warehouseId.HasValue)
        {
            query = query.Where(po => po.WarehouseId == warehouseId.Value);
        }

        var normalizedSearch = ServiceHelpers.NormalizeOptionalText(search);

        if (normalizedSearch is not null)
        {
            // البحث بيشتغل باللغتين (عربي/إنجليزي) في اسم المورد والمخزن والمنتج.
            if (int.TryParse(normalizedSearch, out var orderId))
            {
                query = query.Where(po =>
                    po.PurchaseOrderId == orderId
                    || po.Supplier.Name.Contains(normalizedSearch)
                    || (po.Supplier.NameEn != null && po.Supplier.NameEn.Contains(normalizedSearch))
                    || po.Warehouse.Name.Contains(normalizedSearch)
                    || (po.Warehouse.NameEn != null && po.Warehouse.NameEn.Contains(normalizedSearch))
                    || po.Items.Any(item =>
                        item.Product.Name.Contains(normalizedSearch)
                        || (item.Product.NameEn != null && item.Product.NameEn.Contains(normalizedSearch))
                        || item.Product.Code.Contains(normalizedSearch)));
            }
            else
            {
                query = query.Where(po =>
                    po.Supplier.Name.Contains(normalizedSearch)
                    || (po.Supplier.NameEn != null && po.Supplier.NameEn.Contains(normalizedSearch))
                    || po.Warehouse.Name.Contains(normalizedSearch)
                    || (po.Warehouse.NameEn != null && po.Warehouse.NameEn.Contains(normalizedSearch))
                    || po.Items.Any(item =>
                        item.Product.Name.Contains(normalizedSearch)
                        || (item.Product.NameEn != null && item.Product.NameEn.Contains(normalizedSearch))
                        || item.Product.Code.Contains(normalizedSearch)));
            }
        }

        var totalCount = await query.CountAsync(ct);

        var orders = await query
            .OrderByDescending(po => po.OrderDate)
            .ThenByDescending(po => po.PurchaseOrderId)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        var result = new PagedResult<PurchaseOrderDto>
        {
            Items = orders.Select(order => MapToDto(order, _language.IsEnglish)).ToList(),
            Page = normalizedPage,
            PageSize = normalizedPageSize,
            TotalCount = totalCount
        };

        return ServiceResult<PagedResult<PurchaseOrderDto>>.Success(result);
    }

    // =========================================================
    // 2. GET PURCHASE ORDER BY ID
    // =========================================================

    public async Task<ServiceResult<PurchaseOrderDto>>
        GetPurchaseOrderByIdAsync(
            int purchaseOrderId,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        if (purchaseOrderId <= 0)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(
                "Purchase order ID must be a positive value.",
                statusCode: 400);
        }

        var order = await BuildDetailsQuery()
            .FirstOrDefaultAsync(
                po => po.PurchaseOrderId == purchaseOrderId
                   && po.CompanyId == companyId.Value,
                ct);

        if (order is null)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(
                "Purchase order was not found.",
                statusCode: 404);
        }

        return ServiceResult<PurchaseOrderDto>.Success(MapToDto(order, _language.IsEnglish));
    }

    // =========================================================
    // 3. CANCEL PURCHASE ORDER
    // Allowed only while the order is Sent or PartiallyReceived.
    // A partially received order can be cancelled to close its remaining balance;
    // previously received quantities and stock movements remain untouched.
    // =========================================================

    public async Task<ServiceResult<PurchaseOrderDto>>
        CancelPurchaseOrderAsync(
            int purchaseOrderId,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        if (purchaseOrderId <= 0)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(
                "Purchase order ID must be a positive value.",
                statusCode: 400);
        }

        // Keep this query tracked so SQL Server RowVersion is used as the
        // optimistic concurrency token when the status is updated.
        var order = await _dbContext.Set<PurchaseOrder>()
            .FirstOrDefaultAsync(
                po => po.PurchaseOrderId == purchaseOrderId
                   && po.CompanyId == companyId.Value,
                ct);

        if (order is null)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(
                "Purchase order was not found.",
                statusCode: 404);
        }

        if (order.Status != PurchaseOrderStatus.Sent
            && order.Status != PurchaseOrderStatus.PartiallyReceived)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(
                "Only Sent or PartiallyReceived purchase orders can be cancelled.",
                statusCode: 409);
        }

        order.Status = PurchaseOrderStatus.Cancelled;

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<PurchaseOrderDto>.Failure(
                "The purchase order changed while it was being cancelled. Reload it and try again.",
                statusCode: 409);
        }

        return await GetPurchaseOrderByIdAsync(purchaseOrderId, ct);
    }

    // =========================================================
    // PRIVATE QUERY + DTO MAPPING
    // =========================================================

    private IQueryable<PurchaseOrder> BuildDetailsQuery()
    {
        return _dbContext.Set<PurchaseOrder>()
            .AsNoTracking()
            .AsSplitQuery()
            .Include(po => po.Supplier)
            .Include(po => po.Warehouse)
            .Include(po => po.CreatedByUser)
            .Include(po => po.Items)
                .ThenInclude(item => item.Product);
    }

    private static PurchaseOrderDto MapToDto(PurchaseOrder order, bool english)
    {
        var items = order.Items
            .OrderBy(item => item.PurchaseOrderItemId)
            .Select(item => new PurchaseOrderItemDto
            {
                PurchaseOrderItemId = item.PurchaseOrderItemId,
                ProductId = item.ProductId,
                ProductCode = item.Product?.Code ?? string.Empty,
                ProductName = NameLocalizer.Resolve(item.Product?.Name, item.Product?.NameEn, english),
                Unit = NameLocalizer.Resolve(item.Product?.Unit, item.Product?.UnitEn, english),
                OrderedQty = item.OrderedQty,
                ReceivedQty = item.ReceivedQty,
                DamagedQty = item.DamagedQty,
                UsableReceivedQty = item.ReceivedQty - item.DamagedQty,
                RemainingQty = item.OrderedQty - item.ReceivedQty,
                UnitCost = item.UnitCost,
                LineTotal = item.OrderedQty * item.UnitCost
            })
            .ToList();

        return new PurchaseOrderDto
        {
            PurchaseOrderId = order.PurchaseOrderId,
            PurchaseRequestId = order.PurchaseRequestId,

            SupplierId = order.SupplierId,
            SupplierName = NameLocalizer.Resolve(order.Supplier?.Name, order.Supplier?.NameEn, english),

            WarehouseId = order.WarehouseId,
            WarehouseName = NameLocalizer.Resolve(order.Warehouse?.Name, order.Warehouse?.NameEn, english),

            OrderDate = order.OrderDate,
            ExpectedDeliveryDate = order.ExpectedDeliveryDate,
            ActualDeliveryDate = order.ActualDeliveryDate,
            Status = order.Status.ToString(),

            CreatedByUserId = order.CreatedByUserId,
            CreatedByUserName = order.CreatedByUser?.FullName ?? string.Empty,

            ItemsCount = items.Count,
            TotalOrderedQuantity = items.Sum(item => item.OrderedQty),
            TotalReceivedQuantity = items.Sum(item => item.ReceivedQty),
            TotalDamagedQuantity = items.Sum(item => item.DamagedQty),
            TotalUsableReceivedQuantity = items.Sum(item => item.UsableReceivedQty),
            TotalRemainingQuantity = items.Sum(item => item.RemainingQty),
            TotalAmount = items.Sum(item => item.LineTotal),

            Items = items
        };
    }
}
