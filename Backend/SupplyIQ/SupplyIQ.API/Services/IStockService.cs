using SupplyIQ.API.Common;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Services;



public interface IStockService
{
    Task<ServiceResult<StockMovement>> RecordInAsync(
        int productId,
        int warehouseId,
        int quantity,
        string? reason = null,
        CancellationToken ct = default);

    Task<ServiceResult<StockMovement>> RecordOutAsync(
        int productId,
        int warehouseId,
        int quantity,
        string? reason = null,
        CancellationToken ct = default);

    Task<ServiceResult<StockMovement>> RecordTransferAsync(
        int productId,
        int fromWarehouseId,
        int toWarehouseId,
        int quantity,
        string? reason = null,
        CancellationToken ct = default);
}
