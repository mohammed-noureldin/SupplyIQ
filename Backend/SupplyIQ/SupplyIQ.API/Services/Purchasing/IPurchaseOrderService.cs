using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.PurchaseOrders;

namespace SupplyIQ.API.Services;

public interface IPurchaseOrderService
{
    Task<ServiceResult<PagedResult<PurchaseOrderDto>>> GetPurchaseOrdersAsync(
        string? status = null,
        int? supplierId = null,
        int? warehouseId = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<ServiceResult<PurchaseOrderDto>> GetPurchaseOrderByIdAsync(
        int purchaseOrderId,
        CancellationToken ct = default);

    Task<ServiceResult<PurchaseOrderDto>> CancelPurchaseOrderAsync(
        int purchaseOrderId,
        CancellationToken ct = default);
}
