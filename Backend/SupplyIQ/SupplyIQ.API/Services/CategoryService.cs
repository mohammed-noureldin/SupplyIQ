using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.Categories;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Localization;

namespace SupplyIQ.API.Services;

public class CategoryService : ICategoryService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly ILanguageContext _language;

    public CategoryService(
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        ILanguageContext language)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _language = language;
    }

    public async Task<ServiceResult<PagedResult<CategoryDto>>> GetCategoriesAsync(
        int page = 1,
        int pageSize = 20,
        string? search = null,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<CategoryDto>>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var query = _dbContext.Categories.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            // البحث بيشتغل باللغتين (عربي/إنجليزي) في الاسم والوصف.
            query = query.Where(c =>
                c.Name.Contains(term) ||
                (c.NameEn != null && c.NameEn.Contains(term)) ||
                (c.Description != null && c.Description.Contains(term)) ||
                (c.DescriptionEn != null && c.DescriptionEn.Contains(term)));
        }

        var projected = ProjectToDto(
            query
                .OrderBy(c => _language.IsEnglish && !string.IsNullOrEmpty(c.NameEn) ? c.NameEn : c.Name)
                .ThenBy(c => c.CategoryId),
            _language.IsEnglish);

        var result = await ServiceHelpers.ToPagedResultAsync(projected, page, pageSize, ct);
        return ServiceResult<PagedResult<CategoryDto>>.Success(result, statusCode: 200);
    }

    public async Task<ServiceResult<CategoryDto>> GetCategoryByIdAsync(int categoryId, CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<CategoryDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var category = await ProjectToDto(
            _dbContext.Categories
                .AsNoTracking()
                .Where(c => c.CategoryId == categoryId),
            _language.IsEnglish)
            .FirstOrDefaultAsync(ct);

        if (category is null)
        {
            return ServiceResult<CategoryDto>.Failure(
                $"Category {categoryId} was not found.",
                statusCode: 404);
        }

        return ServiceResult<CategoryDto>.Success(category, statusCode: 200);
    }

    public async Task<ServiceResult<CategoryDto>> CreateCategoryAsync(CreateCategoryDto dto, CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<CategoryDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var name = dto.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<CategoryDto>.Failure(
                "Category name is required.",
                statusCode: 400);
        }

        var nameLower = name.ToLower();
        var duplicateExists = await _dbContext.Categories
            .AsNoTracking()
            .AnyAsync(c => c.Name.ToLower() == nameLower, ct);

        if (duplicateExists)
        {
            return ServiceResult<CategoryDto>.Failure(
                $"A category named '{name}' already exists in your company.",
                statusCode: 409);
        }

        var category = new Category
        {
            CompanyId = companyId.Value,
            Name = name,
            Description = ServiceHelpers.NormalizeOptionalText(dto.Description),
            IsActive = dto.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Categories.Add(category);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<CategoryDto>.Failure(
                $"A category named '{name}' already exists in your company.",
                statusCode: 409);
        }

        return ServiceResult<CategoryDto>.Success(
            MapToDto(category, _language.IsEnglish),
            statusCode: 201);
    }

    public async Task<ServiceResult<CategoryDto>> UpdateCategoryAsync(
        int categoryId,
        UpdateCategoryDto dto,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<CategoryDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var category = await _dbContext.Categories
            .FirstOrDefaultAsync(c => c.CategoryId == categoryId, ct);

        if (category is null)
        {
            return ServiceResult<CategoryDto>.Failure(
                $"Category {categoryId} was not found.",
                statusCode: 404);
        }

        var name = dto.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<CategoryDto>.Failure(
                "Category name is required.",
                statusCode: 400);
        }

        var nameLower = name.ToLower();
        var duplicateExists = await _dbContext.Categories
            .AsNoTracking()
            .AnyAsync(c =>
                c.CategoryId != categoryId &&
                (c.Name.ToLower() == nameLower ||
                 (c.NameEn != null && c.NameEn.ToLower() == nameLower)),
                ct);

        if (duplicateExists)
        {
            return ServiceResult<CategoryDto>.Failure(
                $"A category named '{name}' already exists in your company.",
                statusCode: 409);
        }

        if (_language.IsEnglish && !string.IsNullOrEmpty(category.NameEn))
        {
            category.NameEn = name;
        }
        else
        {
            category.Name = name;
        }

        var description = ServiceHelpers.NormalizeOptionalText(dto.Description);
        if (_language.IsEnglish && !string.IsNullOrEmpty(category.DescriptionEn))
        {
            category.DescriptionEn = description;
        }
        else
        {
            category.Description = description;
        }

        if (dto.IsActive.HasValue)
        {
            category.IsActive = dto.IsActive.Value;
        }

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<CategoryDto>.Failure(
                $"A category named '{name}' already exists in your company.",
                statusCode: 409);
        }

        return ServiceResult<CategoryDto>.Success(
            MapToDto(category, _language.IsEnglish),
            statusCode: 200);
    }

    public async Task<ServiceResult<bool>> DeleteCategoryAsync(int categoryId, CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<bool>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var category = await _dbContext.Categories
            .FirstOrDefaultAsync(c => c.CategoryId == categoryId, ct);

        if (category is null)
        {
            return ServiceResult<bool>.Failure(
                $"Category {categoryId} was not found.",
                statusCode: 404);
        }

        var hasProducts = await _dbContext.Products
            .AsNoTracking()
            .AnyAsync(p => p.CategoryId == categoryId, ct);

        if (hasProducts)
        {
            return ServiceResult<bool>.Failure(
                "Category is referenced by existing products; deactivate it instead.",
                statusCode: 409);
        }

        _dbContext.Categories.Remove(category);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsForeignKeyViolation(ex))
        {
            return ServiceResult<bool>.Failure(
                "Category is referenced by existing products; deactivate it instead.",
                statusCode: 409);
        }

        return ServiceResult<bool>.Success(true, statusCode: 204);
    }

    // english = true means the request asked for English ("X-Language: en").
    // Same DTO shape; only the value of Name/Description changes, with a fallback to the Arabic one.
    private static IQueryable<CategoryDto> ProjectToDto(IQueryable<Category> query, bool english) =>
        query.Select(c => new CategoryDto
        {
            CategoryId = c.CategoryId,
            Name = english && !string.IsNullOrEmpty(c.NameEn) ? c.NameEn : c.Name,
            Description = english && !string.IsNullOrEmpty(c.DescriptionEn) ? c.DescriptionEn : c.Description,
            IsActive = c.IsActive,
            CreatedAt = c.CreatedAt
        });

    private static CategoryDto MapToDto(Category category, bool english) => new()
    {
        CategoryId = category.CategoryId,
        Name = NameLocalizer.Resolve(category.Name, category.NameEn, english),
        Description = string.IsNullOrWhiteSpace(category.Description) && string.IsNullOrWhiteSpace(category.DescriptionEn)
            ? null
            : NameLocalizer.Resolve(category.Description, category.DescriptionEn, english),
        IsActive = category.IsActive,
        CreatedAt = category.CreatedAt
    };
}
