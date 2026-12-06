using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.Warehouses;

namespace SupplyIQ.API.Services;

public interface IWarehouseService
{
    Task<ServiceResult<PagedResult<WarehouseDto>>> GetWarehousesAsync(
        int page = 1,
        int pageSize = 20,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default);

    Task<ServiceResult<WarehouseDto>> GetWarehouseByIdAsync(int warehouseId, CancellationToken ct = default);

    Task<ServiceResult<WarehouseDto>> CreateWarehouseAsync(CreateWarehouseDto dto, CancellationToken ct = default);

    Task<ServiceResult<WarehouseDto>> UpdateWarehouseAsync(
        int warehouseId,
        UpdateWarehouseDto dto,
        CancellationToken ct = default);

    Task<ServiceResult<WarehouseDto>> UpdateWarehouseStatusAsync(
        int warehouseId,
        UpdateWarehouseStatusDto dto,
        CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteWarehouseAsync(int warehouseId, CancellationToken ct = default);
}
