using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.Categories;

namespace SupplyIQ.API.Services;

public interface ICategoryService
{
    Task<ServiceResult<PagedResult<CategoryDto>>> GetCategoriesAsync(
        int page = 1,
        int pageSize = 20,
        string? search = null,
        CancellationToken ct = default);

    Task<ServiceResult<CategoryDto>> GetCategoryByIdAsync(int categoryId, CancellationToken ct = default);

    Task<ServiceResult<CategoryDto>> CreateCategoryAsync(CreateCategoryDto dto, CancellationToken ct = default);

    Task<ServiceResult<CategoryDto>> UpdateCategoryAsync(int categoryId, UpdateCategoryDto dto, CancellationToken ct = default);

    Task<ServiceResult<bool>> DeleteCategoryAsync(int categoryId, CancellationToken ct = default);
}
