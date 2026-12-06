using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.Products;

namespace SupplyIQ.API.Services;

public interface IProductService
{
    Task<ServiceResult<PagedResult<ProductDto>>> GetProductsAsync(
        int page = 1,
        int pageSize = 20,
        string? search = null,
        int? categoryId = null,
        bool? isActive = null,
        CancellationToken ct = default);

    Task<ServiceResult<ProductDto>> GetProductByIdAsync(int productId, CancellationToken ct = default);

    Task<ServiceResult<ProductDto>> CreateProductAsync(CreateProductDto dto, CancellationToken ct = default);

    Task<ServiceResult<ProductDto>> UpdateProductAsync(int productId, UpdateProductDto dto, CancellationToken ct = default);

    Task<ServiceResult<ProductDto>> UpdateProductStatusAsync(
        int productId,
        UpdateProductStatusDto dto,
        CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteProductAsync(int productId, CancellationToken ct = default);
}
