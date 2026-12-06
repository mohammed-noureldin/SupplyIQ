using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.Products;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Services;

public class ProductService : IProductService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;

    public ProductService(AppDbContext dbContext, ITenantProvider tenantProvider)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
    }

    public async Task<ServiceResult<PagedResult<ProductDto>>> GetProductsAsync(
        int page = 1,
        int pageSize = 20,
        string? search = null,
        int? categoryId = null,
        bool? isActive = null,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<ProductDto>>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var query = _dbContext.Products.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.Name.Contains(term) || p.Code.Contains(term));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
        }

        if (isActive.HasValue)
        {
            query = query.Where(p => p.IsActive == isActive.Value);
        }

        var projected = ProjectToDto(query
            .OrderBy(p => p.Name)
            .ThenBy(p => p.ProductId));

        var result = await ServiceHelpers.ToPagedResultAsync(projected, page, pageSize, ct);
        return ServiceResult<PagedResult<ProductDto>>.Success(result, statusCode: 200);
    }

    public async Task<ServiceResult<ProductDto>> GetProductByIdAsync(int productId, CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<ProductDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var product = await ProjectToDto(_dbContext.Products
            .AsNoTracking()
            .Where(p => p.ProductId == productId))
            .FirstOrDefaultAsync(ct);

        if (product is null)
        {
            return ServiceResult<ProductDto>.Failure(
                $"Product {productId} was not found.",
                statusCode: 404);
        }

        return ServiceResult<ProductDto>.Success(product, statusCode: 200);
    }

    public async Task<ServiceResult<ProductDto>> CreateProductAsync(CreateProductDto dto, CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<ProductDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var validation = await ValidateAndNormalizeAsync(
            existingProductId: null,
            dto.CategoryId,
            dto.Code,
            dto.Barcode,
            dto.Name,
            dto.Description,
            dto.Unit,
            dto.Price,
            dto.MinStockLevel,
            ct);

        if (validation.Failure is not null)
        {
            return validation.Failure;
        }

        var input = validation.Value!;
        var product = new Product
        {
            CompanyId = companyId.Value,
            CategoryId = dto.CategoryId,
            Code = input.Code,
            Barcode = input.Barcode,
            Name = input.Name,
            Description = input.Description,
            Unit = input.Unit,
            Price = dto.Price,
            MinStockLevel = dto.MinStockLevel,
            IsActive = dto.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _dbContext.Products.Add(product);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<ProductDto>.Failure(
                "A product with this code or barcode already exists in your company.",
                statusCode: 409);
        }

        return ServiceResult<ProductDto>.Success(MapToDto(product, input.CategoryName), statusCode: 201);
    }

    public async Task<ServiceResult<ProductDto>> UpdateProductAsync(
        int productId,
        UpdateProductDto dto,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<ProductDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var product = await _dbContext.Products
            .FirstOrDefaultAsync(p => p.ProductId == productId, ct);

        if (product is null)
        {
            return ServiceResult<ProductDto>.Failure(
                $"Product {productId} was not found.",
                statusCode: 404);
        }

        var validation = await ValidateAndNormalizeAsync(
            existingProductId: productId,
            dto.CategoryId,
            dto.Code,
            dto.Barcode,
            dto.Name,
            dto.Description,
            dto.Unit,
            dto.Price,
            dto.MinStockLevel,
            ct);

        if (validation.Failure is not null)
        {
            return validation.Failure;
        }

        var input = validation.Value!;
        product.CategoryId = dto.CategoryId;
        product.Code = input.Code;
        product.Barcode = input.Barcode;
        product.Name = input.Name;
        product.Description = input.Description;
        product.Unit = input.Unit;
        product.Price = dto.Price;
        product.MinStockLevel = dto.MinStockLevel;

        if (dto.IsActive.HasValue)
        {
            product.IsActive = dto.IsActive.Value;
        }

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<ProductDto>.Failure(
                "A product with this code or barcode already exists in your company.",
                statusCode: 409);
        }

        return ServiceResult<ProductDto>.Success(MapToDto(product, input.CategoryName), statusCode: 200);
    }

    public async Task<ServiceResult<ProductDto>> UpdateProductStatusAsync(
        int productId,
        UpdateProductStatusDto dto,
        CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<ProductDto>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var product = await _dbContext.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.ProductId == productId, ct);

        if (product is null)
        {
            return ServiceResult<ProductDto>.Failure(
                $"Product {productId} was not found.",
                statusCode: 404);
        }

        product.IsActive = dto.IsActive;
        await _dbContext.SaveChangesAsync(ct);

        return ServiceResult<ProductDto>.Success(MapToDto(product, product.Category.Name), statusCode: 200);
    }

    public async Task<ServiceResult<bool>> DeleteProductAsync(int productId, CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        if (!companyId.HasValue)
        {
            return ServiceResult<bool>.Failure(
                "Tenant context is missing from authentication token.",
                statusCode: 401);
        }

        var product = await _dbContext.Products
            .FirstOrDefaultAsync(p => p.ProductId == productId, ct);

        if (product is null)
        {
            return ServiceResult<bool>.Failure(
                $"Product {productId} was not found.",
                statusCode: 404);
        }

        var hasBalances = await _dbContext.StockBalances
            .AsNoTracking()
            .AnyAsync(sb => sb.ProductId == productId, ct);

        var hasMovements = hasBalances || await _dbContext.StockMovements
            .AsNoTracking()
            .AnyAsync(sm => sm.ProductId == productId, ct);

        if (hasMovements)
        {
            return ServiceResult<bool>.Failure(
                "Product is referenced by stock or purchasing records; deactivate it instead.",
                statusCode: 409);
        }

        _dbContext.Products.Remove(product);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ServiceHelpers.IsForeignKeyViolation(ex))
        {
            return ServiceResult<bool>.Failure(
                "Product is referenced by stock or purchasing records; deactivate it instead.",
                statusCode: 409);
        }

        return ServiceResult<bool>.Success(true, statusCode: 204);
    }

    private async Task<(ValidatedProductInput? Value, ServiceResult<ProductDto>? Failure)> ValidateAndNormalizeAsync(
        int? existingProductId,
        int categoryId,
        string code,
        string? barcode,
        string name,
        string? description,
        string unit,
        decimal price,
        int minStockLevel,
        CancellationToken ct)
    {
        var normalizedCode = code.Trim();
        var normalizedName = name.Trim();
        var normalizedUnit = unit.Trim();
        var normalizedBarcode = ServiceHelpers.NormalizeOptionalText(barcode);
        var normalizedDescription = ServiceHelpers.NormalizeOptionalText(description);

        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            return (null, ServiceResult<ProductDto>.Failure("Product code is required.", statusCode: 400));
        }

        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            return (null, ServiceResult<ProductDto>.Failure("Product name is required.", statusCode: 400));
        }

        if (string.IsNullOrWhiteSpace(normalizedUnit))
        {
            return (null, ServiceResult<ProductDto>.Failure("Product unit is required.", statusCode: 400));
        }

        if (price < 0)
        {
            return (null, ServiceResult<ProductDto>.Failure("Price must be non-negative.", statusCode: 400));
        }

        if (minStockLevel < 0)
        {
            return (null, ServiceResult<ProductDto>.Failure("MinStockLevel must be non-negative.", statusCode: 400));
        }

        var categoryName = await _dbContext.Categories
            .AsNoTracking()
            .Where(c => c.CategoryId == categoryId)
            .Select(c => c.Name)
            .FirstOrDefaultAsync(ct);

        if (categoryName is null)
        {
            return (null, ServiceResult<ProductDto>.Failure($"Category {categoryId} was not found.", statusCode: 404));
        }

        var codeLower = normalizedCode.ToLower();
        var duplicateCode = await _dbContext.Products
            .AsNoTracking()
            .AnyAsync(p =>
                (!existingProductId.HasValue || p.ProductId != existingProductId.Value) &&
                p.Code.ToLower() == codeLower,
                ct);

        if (duplicateCode)
        {
            return (null, ServiceResult<ProductDto>.Failure(
                $"A product with code '{normalizedCode}' already exists in your company.",
                statusCode: 409));
        }

        if (normalizedBarcode is not null)
        {
            var barcodeLower = normalizedBarcode.ToLower();
            var duplicateBarcode = await _dbContext.Products
                .AsNoTracking()
                .AnyAsync(p =>
                    (!existingProductId.HasValue || p.ProductId != existingProductId.Value) &&
                    p.Barcode != null &&
                    p.Barcode.ToLower() == barcodeLower,
                    ct);

            if (duplicateBarcode)
            {
                return (null, ServiceResult<ProductDto>.Failure(
                    $"A product with barcode '{normalizedBarcode}' already exists in your company.",
                    statusCode: 409));
            }
        }

        return (new ValidatedProductInput(
            CategoryName: categoryName,
            Code: normalizedCode,
            Barcode: normalizedBarcode,
            Name: normalizedName,
            Description: normalizedDescription,
            Unit: normalizedUnit), null);
    }

    private static IQueryable<ProductDto> ProjectToDto(IQueryable<Product> query) =>
        query.Select(p => new ProductDto
        {
            ProductId = p.ProductId,
            CategoryId = p.CategoryId,
            CategoryName = p.Category.Name,
            Code = p.Code,
            Barcode = p.Barcode,
            Name = p.Name,
            Description = p.Description,
            Unit = p.Unit,
            Price = p.Price,
            MinStockLevel = p.MinStockLevel,
            IsActive = p.IsActive,
            CreatedAt = p.CreatedAt
        });

    private static ProductDto MapToDto(Product product, string categoryName) => new()
    {
        ProductId = product.ProductId,
        CategoryId = product.CategoryId,
        CategoryName = categoryName,
        Code = product.Code,
        Barcode = product.Barcode,
        Name = product.Name,
        Description = product.Description,
        Unit = product.Unit,
        Price = product.Price,
        MinStockLevel = product.MinStockLevel,
        IsActive = product.IsActive,
        CreatedAt = product.CreatedAt
    };

    private sealed record ValidatedProductInput(
        string CategoryName,
        string Code,
        string? Barcode,
        string Name,
        string? Description,
        string Unit);
}
