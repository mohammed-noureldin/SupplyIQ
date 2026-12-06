using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.Stock;

namespace SupplyIQ.API.Services;

public interface IStockManagementService
{
    Task<ServiceResult<PagedResult<StockBalanceDto>>> GetBalancesAsync(
        int? productId = null,
        int? warehouseId = null,
        bool? lowStockOnly = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<ServiceResult<PagedResult<LowStockProductDto>>> GetLowStockProductsAsync(
        string? search = null,
        int? categoryId = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<ServiceResult<PagedResult<StockMovementDto>>> GetMovementsAsync(
        int? productId = null,
        int? warehouseId = null,
        string? movementType = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<ServiceResult<StockMovementDto>> RecordInAsync(RecordStockInDto dto, CancellationToken ct = default);

    Task<ServiceResult<StockMovementDto>> RecordOutAsync(RecordStockOutDto dto, CancellationToken ct = default);

    Task<ServiceResult<StockMovementDto>> RecordTransferAsync(RecordStockTransferDto dto, CancellationToken ct = default);
}
