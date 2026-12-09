using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.Purchasing;

namespace SupplyIQ.API.Services;

public interface ISupplierService
{
    // Get all suppliers
    Task<ServiceResult<PagedResult<SupplierDto>>> GetSuppliersAsync(
        int page = 1,
        int pageSize = 20,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default);

    // Get supplier by ID
    Task<ServiceResult<SupplierDto>> GetSupplierByIdAsync(
        int supplierId,
        CancellationToken ct = default);

    // Create supplier
    Task<ServiceResult<SupplierDto>> CreateSupplierAsync(
        CreateSupplierDto dto,
        CancellationToken ct = default);

    // Update supplier
    Task<ServiceResult<SupplierDto>> UpdateSupplierAsync(
        int supplierId,
        UpdateSupplierDto dto,
        CancellationToken ct = default);

    // Get products supplied by a supplier
    Task<ServiceResult<List<SupplierProductDto>>> GetSupplierProductsAsync(
        int supplierId,
        CancellationToken ct = default);

    // Add product to supplier
    Task<ServiceResult<SupplierProductDto>> AddSupplierProductAsync(
        int supplierId,
        SupplierProductDto dto,
        CancellationToken ct = default);

    // Update supplier product price and lead time
    Task<ServiceResult<SupplierProductDto>> UpdateSupplierProductAsync(
        int supplierId,
        int productId,
        SupplierProductDto dto,
        CancellationToken ct = default);
}