using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.Purchasing;
using SupplyIQ.API.Entities.Purchasing;
using SupplyIQ.API.Localization;

namespace SupplyIQ.API.Services;

public class SupplierService : ISupplierService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly ILanguageContext _language;

    public SupplierService(
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        ILanguageContext language)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _language = language;
    }

    // =====================================================
    // 1. GET ALL SUPPLIERS
    // =====================================================

    public async Task<ServiceResult<PagedResult<SupplierDto>>> GetSuppliersAsync(
        int page = 1,
        int pageSize = 20,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<SupplierDto>>.Failure(
                "Tenant context is missing from authentication token.",
                401);
        }

        var query = _dbContext.Set<Supplier>()
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();

            // البحث بيشتغل باللغتين: عربي أو إنجليزي.
            query = query.Where(s =>
                s.Name.Contains(term) ||
                (s.NameEn != null && s.NameEn.Contains(term)) ||
                (s.Phone != null && s.Phone.Contains(term)) ||
                (s.Email != null && s.Email.Contains(term)));
        }

        if (isActive.HasValue)
        {
            query = query.Where(s =>
                s.IsActive == isActive.Value);
        }

        var projected = ProjectToDto(
            query
                .OrderBy(s => _language.IsEnglish && !string.IsNullOrEmpty(s.NameEn) ? s.NameEn : s.Name)
                .ThenBy(s => s.SupplierId),
            _language.IsEnglish);

        var result = await ServiceHelpers.ToPagedResultAsync(
            projected,
            page,
            pageSize,
            ct);

        return ServiceResult<PagedResult<SupplierDto>>.Success(
            result,
            200);
    }

    // =====================================================
    // 2. GET SUPPLIER BY ID
    // =====================================================

    public async Task<ServiceResult<SupplierDto>> GetSupplierByIdAsync(
        int supplierId,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<SupplierDto>.Failure(
                "Tenant context is missing from authentication token.",
                401);
        }

        var supplier = await ProjectToDto(
            _dbContext.Set<Supplier>()
                .AsNoTracking()
                .Where(s => s.SupplierId == supplierId),
            _language.IsEnglish)
            .FirstOrDefaultAsync(ct);

        if (supplier == null)
        {
            return ServiceResult<SupplierDto>.Failure(
                $"Supplier {supplierId} was not found.",
                404);
        }

        return ServiceResult<SupplierDto>.Success(
            supplier,
            200);
    }

    // =====================================================
    // 3. CREATE SUPPLIER
    // =====================================================

    public async Task<ServiceResult<SupplierDto>> CreateSupplierAsync(
        CreateSupplierDto dto,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<SupplierDto>.Failure(
                "Tenant context is missing from authentication token.",
                401);
        }

        var name = dto.Name?.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<SupplierDto>.Failure(
                "Supplier name is required.",
                400);
        }

        var normalizedName = name.ToLower();

        var duplicateExists = await _dbContext.Set<Supplier>()
            .AsNoTracking()
            .AnyAsync(
                s => s.Name.ToLower() == normalizedName,
                ct);

        if (duplicateExists)
        {
            return ServiceResult<SupplierDto>.Failure(
                $"A supplier named '{name}' already exists in your company.",
                409);
        }

        var supplier = new Supplier
        {
            Name = name,

            Phone = ServiceHelpers.NormalizeOptionalText(
                dto.Phone),

            Email = ServiceHelpers.NormalizeOptionalText(
                dto.Email),

            IsActive = true
        };

        _dbContext.Set<Supplier>().Add(supplier);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<SupplierDto>.Failure(
                "A supplier with this name already exists.",
                409);
        }

        return ServiceResult<SupplierDto>.Success(
            MapToDto(supplier, _language.IsEnglish),
            201);
    }

    // =====================================================
    // 4. UPDATE SUPPLIER
    // =====================================================

    public async Task<ServiceResult<SupplierDto>> UpdateSupplierAsync(
        int supplierId,
        UpdateSupplierDto dto,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<SupplierDto>.Failure(
                "Tenant context is missing from authentication token.",
                401);
        }

        var supplier = await _dbContext.Set<Supplier>()
            .FirstOrDefaultAsync(
                s => s.SupplierId == supplierId,
                ct);

        if (supplier == null)
        {
            return ServiceResult<SupplierDto>.Failure(
                $"Supplier {supplierId} was not found.",
                404);
        }

        var name = dto.Name?.Trim();

        if (string.IsNullOrWhiteSpace(name))
        {
            return ServiceResult<SupplierDto>.Failure(
                "Supplier name is required.",
                400);
        }

        var normalizedName = name.ToLower();

        var duplicateExists = await _dbContext.Set<Supplier>()
            .AsNoTracking()
            .AnyAsync(
                s => s.SupplierId != supplierId &&
                     (s.Name.ToLower() == normalizedName ||
                      (s.NameEn != null && s.NameEn.ToLower() == normalizedName)),
                ct);

        if (duplicateExists)
        {
            return ServiceResult<SupplierDto>.Failure(
                $"A supplier named '{name}' already exists.",
                409);
        }

        if (_language.IsEnglish && !string.IsNullOrEmpty(supplier.NameEn))
        {
            supplier.NameEn = name;
        }
        else
        {
            supplier.Name = name;
        }

        supplier.Phone = ServiceHelpers.NormalizeOptionalText(
            dto.Phone);

        supplier.Email = ServiceHelpers.NormalizeOptionalText(
            dto.Email);

        if (dto.IsActive.HasValue)
        {
            supplier.IsActive = dto.IsActive.Value;
        }

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<SupplierDto>.Failure(
                "A supplier with this name already exists.",
                409);
        }

        return ServiceResult<SupplierDto>.Success(
            MapToDto(supplier, _language.IsEnglish),
            200);
    }

    // =====================================================
    // 5. GET SUPPLIER PRODUCTS
    // =====================================================

    public async Task<ServiceResult<List<SupplierProductDto>>>
        GetSupplierProductsAsync(
            int supplierId,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<List<SupplierProductDto>>.Failure(
                "Tenant context is missing from authentication token.",
                401);
        }

        var supplierExists = await _dbContext.Set<Supplier>()
            .AsNoTracking()
            .AnyAsync(
                s => s.SupplierId == supplierId,
                ct);

        if (!supplierExists)
        {
            return ServiceResult<List<SupplierProductDto>>.Failure(
                $"Supplier {supplierId} was not found.",
                404);
        }

        var products = await ProjectSupplierProductsToDto(
            _dbContext.Set<SupplierProduct>()
                .AsNoTracking()
                .Where(sp => sp.SupplierId == supplierId)
                .OrderBy(sp => sp.Product.Name)
                .ThenBy(sp => sp.SupplierProductId),
            _language.IsEnglish)
            .ToListAsync(ct);

        return ServiceResult<List<SupplierProductDto>>.Success(
            products,
            200);
    }

    // =====================================================
    // 6. ADD PRODUCT TO SUPPLIER
    // =====================================================

    public async Task<ServiceResult<SupplierProductDto>>
        AddSupplierProductAsync(
            int supplierId,
            SupplierProductDto dto,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Tenant context is missing from authentication token.",
                401);
        }

        var supplier = await _dbContext.Set<Supplier>()
            .FirstOrDefaultAsync(
                s => s.SupplierId == supplierId,
                ct);

        if (supplier == null)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Supplier was not found.",
                404);
        }

        if (!supplier.IsActive)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Cannot add products to an inactive supplier.",
                409);
        }

        if (dto.UnitCost <= 0)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Unit cost must be greater than zero.",
                400);
        }

        if (dto.LeadTimeDays < 0)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Lead time cannot be negative.",
                400);
        }

        // Validate that the product belongs to the current company
        // and is active.

        var productExists = await _dbContext.Products
            .AsNoTracking()
            .AnyAsync(
                p => p.ProductId == dto.ProductId &&
                     p.IsActive,
                ct);

        if (!productExists)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Product was not found or is inactive in your company.",
                404);
        }

        // Prevent duplicate supplier-product relationships.

        var duplicateExists = await _dbContext.Set<SupplierProduct>()
            .AsNoTracking()
            .AnyAsync(
                sp => sp.SupplierId == supplierId &&
                      sp.ProductId == dto.ProductId,
                ct);

        if (duplicateExists)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "This supplier already provides this product. Update its existing price instead.",
                409);
        }

        var supplierProduct = new SupplierProduct
        {
            SupplierId = supplierId,
            ProductId = dto.ProductId,
            UnitCost = dto.UnitCost,
            LeadTimeDays = dto.LeadTimeDays
        };

        _dbContext.Set<SupplierProduct>().Add(supplierProduct);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "This supplier-product relationship already exists.",
                409);
        }

        var result = await ProjectSupplierProductsToDto(
            _dbContext.Set<SupplierProduct>()
                .AsNoTracking()
                .Where(sp =>
                    sp.SupplierProductId ==
                    supplierProduct.SupplierProductId),
            _language.IsEnglish)
            .FirstAsync(ct);

        return ServiceResult<SupplierProductDto>.Success(
            result,
            201);
    }

    // =====================================================
    // 7. UPDATE SUPPLIER PRODUCT
    // =====================================================

    public async Task<ServiceResult<SupplierProductDto>>
        UpdateSupplierProductAsync(
            int supplierId,
            int productId,
            SupplierProductDto dto,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Tenant context is missing from authentication token.",
                401);
        }

        if (dto.ProductId != productId)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "ProductId in the request must match the route ProductId.",
                400);
        }

        if (dto.UnitCost <= 0)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Unit cost must be greater than zero.",
                400);
        }

        if (dto.LeadTimeDays < 0)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Lead time cannot be negative.",
                400);
        }

        var supplier = await _dbContext.Set<Supplier>()
            .FirstOrDefaultAsync(
                s => s.SupplierId == supplierId,
                ct);

        if (supplier == null)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Supplier was not found.",
                404);
        }

        if (!supplier.IsActive)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Cannot update products of an inactive supplier.",
                409);
        }

        var productExists = await _dbContext.Products
            .AsNoTracking()
            .AnyAsync(
                p => p.ProductId == productId &&
                     p.IsActive,
                ct);

        if (!productExists)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Product was not found or is inactive in your company.",
                404);
        }

        var supplierProduct = await _dbContext.Set<SupplierProduct>()
            .FirstOrDefaultAsync(
                sp => sp.SupplierId == supplierId &&
                      sp.ProductId == productId,
                ct);

        if (supplierProduct == null)
        {
            return ServiceResult<SupplierProductDto>.Failure(
                "Supplier-product relationship was not found.",
                404);
        }

        supplierProduct.UnitCost = dto.UnitCost;
        supplierProduct.LeadTimeDays = dto.LeadTimeDays;

        await _dbContext.SaveChangesAsync(ct);

        var result = await ProjectSupplierProductsToDto(
            _dbContext.Set<SupplierProduct>()
                .AsNoTracking()
                .Where(sp =>
                    sp.SupplierProductId ==
                    supplierProduct.SupplierProductId),
            _language.IsEnglish)
            .FirstAsync(ct);

        return ServiceResult<SupplierProductDto>.Success(
            result,
            200);
    }

    // =====================================================
    // MAPPING HELPERS
    // =====================================================

    // english = true means the request asked for English ("X-Language: en").
    // The ternary becomes a SQL CASE, so the same DTO fields keep their exact names.
    private static IQueryable<SupplierDto> ProjectToDto(
        IQueryable<Supplier> query,
        bool english)
    {
        return query.Select(s => new SupplierDto
        {
            SupplierId = s.SupplierId,
            Name = english && !string.IsNullOrEmpty(s.NameEn) ? s.NameEn : s.Name,
            Phone = s.Phone,
            Email = s.Email,
            IsActive = s.IsActive
        });
    }

    private static SupplierDto MapToDto(Supplier supplier, bool english)
    {
        return new SupplierDto
        {
            SupplierId = supplier.SupplierId,
            Name = NameLocalizer.Resolve(supplier.Name, supplier.NameEn, english),
            Phone = supplier.Phone,
            Email = supplier.Email,
            IsActive = supplier.IsActive
        };
    }

    private static IQueryable<SupplierProductDto>
        ProjectSupplierProductsToDto(
            IQueryable<SupplierProduct> query,
            bool english)
    {
        return query.Select(sp => new SupplierProductDto
        {
            SupplierProductId = sp.SupplierProductId,
            ProductId = sp.ProductId,
            ProductName = english && !string.IsNullOrEmpty(sp.Product.NameEn) ? sp.Product.NameEn : sp.Product.Name,
            ProductCode = sp.Product.Code,
            Unit = english && !string.IsNullOrEmpty(sp.Product.UnitEn) ? sp.Product.UnitEn : sp.Product.Unit,
            UnitCost = sp.UnitCost,
            LeadTimeDays = sp.LeadTimeDays
        });
    }
}