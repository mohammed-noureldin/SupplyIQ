using System.Data;
using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.PurchaseRequests;
using SupplyIQ.API.Entities.Purchasing;
using SupplyIQ.API.Entities.Purchasing.Enums;
using SupplyIQ.API.Localization;

namespace SupplyIQ.API.Services;

public class PurchaseRequestService : IPurchaseRequestService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly ILanguageContext _language;

    public PurchaseRequestService(
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        ILanguageContext language)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _language = language;
    }

    // =========================================================
    // 1. GET PURCHASE REQUESTS
    // =========================================================

    public async Task<ServiceResult<PagedResult<PurchaseRequestDto>>>
        GetPurchaseRequestsAsync(
            string? status = null,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<PurchaseRequestDto>>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        PurchaseRequestStatus? parsedStatus = null;

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<PurchaseRequestStatus>(
                    status.Trim(), true, out var parsed)
                || !Enum.IsDefined(typeof(PurchaseRequestStatus), parsed))
            {
                return ServiceResult<PagedResult<PurchaseRequestDto>>.Failure(
                    "Invalid purchase request status.",
                    statusCode: 400);
            }

            parsedStatus = parsed;
        }

        var (normalizedPage, normalizedPageSize) =
            ServiceHelpers.NormalizePagination(page, pageSize);

        var query = BuildDetailsQuery()
            .Where(pr => pr.CompanyId == companyId.Value);

        if (parsedStatus.HasValue)
        {
            query = query.Where(pr => pr.Status == parsedStatus.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var requests = await query
            .OrderByDescending(pr => pr.CreatedAt)
            .ThenByDescending(pr => pr.PurchaseRequestId)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        var items = await MapToDtosAsync(requests, companyId.Value, ct);

        var result = new PagedResult<PurchaseRequestDto>
        {
            Items = items,
            Page = normalizedPage,
            PageSize = normalizedPageSize,
            TotalCount = totalCount
        };

        return ServiceResult<PagedResult<PurchaseRequestDto>>.Success(result);
    }

    // =========================================================
    // 2. GET PURCHASE REQUEST BY ID
    // =========================================================

    public async Task<ServiceResult<PurchaseRequestDto>>
        GetPurchaseRequestByIdAsync(
            int purchaseRequestId,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        var request = await BuildDetailsQuery()
            .FirstOrDefaultAsync(
                pr => pr.PurchaseRequestId == purchaseRequestId
                   && pr.CompanyId == companyId.Value,
                ct);

        if (request is null)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Purchase request was not found.",
                statusCode: 404);
        }

        var result = await MapToDtosAsync(
            new List<PurchaseRequest> { request },
            companyId.Value,
            ct);

        return ServiceResult<PurchaseRequestDto>.Success(result[0]);
    }

    // =========================================================
    // 3. CREATE MANUAL PURCHASE REQUEST
    // =========================================================

    public async Task<ServiceResult<PurchaseRequestDto>>
        CreatePurchaseRequestAsync(
            CreatePurchaseRequestDto dto,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        var userId = _tenantProvider.GetUserId();

        if (!companyId.HasValue || !userId.HasValue)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Tenant or user identity is missing.",
                statusCode: 401);
        }

        if (dto.Items is null || dto.Items.Count == 0)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Add at least one product to the purchase request.");
        }

        if (dto.Notes?.Length > 300)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Notes cannot exceed 300 characters.");
        }

        if (dto.Items.Any(i => i.ProductId <= 0 || i.Quantity <= 0))
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Every product and quantity must be a positive value.");
        }

        var duplicateProduct = dto.Items
            .GroupBy(i => i.ProductId)
            .Any(g => g.Count() > 1);

        if (duplicateProduct)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "The same product cannot appear more than once in a purchase request.");
        }

        var supplier = await _dbContext.Set<Supplier>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.SupplierId == dto.SupplierId
                  && s.CompanyId == companyId.Value,
                ct);

        if (supplier is null)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Supplier was not found.",
                statusCode: 404);
        }

        if (!supplier.IsActive)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Supplier is inactive.",
                statusCode: 400);
        }

        var productIds = dto.Items
            .Select(i => i.ProductId)
            .Distinct()
            .ToArray();

        var products = await _dbContext.Products
            .AsNoTracking()
            .Where(p =>
                p.CompanyId == companyId.Value
                && productIds.Contains(p.ProductId))
            .Select(p => new { p.ProductId, p.IsActive })
            .ToListAsync(ct);

        if (products.Count != productIds.Length)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "One or more products were not found in this company.",
                statusCode: 404);
        }

        if (products.Any(p => !p.IsActive))
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Inactive products cannot be added to a purchase request.",
                statusCode: 400);
        }

        var offeredProductIds = await _dbContext.Set<SupplierProduct>()
            .AsNoTracking()
            .Where(sp =>
                sp.CompanyId == companyId.Value
                && sp.SupplierId == dto.SupplierId
                && productIds.Contains(sp.ProductId))
            .Select(sp => sp.ProductId)
            .Distinct()
            .ToListAsync(ct);

        if (offeredProductIds.Count != productIds.Length)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "The selected supplier does not have a registered price for every requested product.",
                statusCode: 409);
        }

        var now = DateTime.UtcNow;

        var request = new PurchaseRequest
        {
            CompanyId = companyId.Value,
            SupplierId = supplier.SupplierId,
            RecommendationId = null,
            Status = dto.SubmitForApproval
                ? PurchaseRequestStatus.PendingApproval
                : PurchaseRequestStatus.Draft,
            Notes = ServiceHelpers.NormalizeOptionalText(dto.Notes),
            CreatedByUserId = userId.Value,
            CreatedAt = now
        };

        foreach (var item in dto.Items)
        {
            request.Items.Add(new PurchaseRequestItem
            {
                CompanyId = companyId.Value,
                ProductId = item.ProductId,
                Quantity = item.Quantity
            });
        }

        _dbContext.Set<PurchaseRequest>().Add(request);

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "A duplicate product line was detected. Refresh and try again.",
                statusCode: 409);
        }
        catch (DbUpdateException ex)
            when (ServiceHelpers.IsForeignKeyViolation(ex))
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "One of the related records is no longer available.",
                statusCode: 409);
        }

        return await GetPurchaseRequestByIdAsync(request.PurchaseRequestId, ct);
    }

    // =========================================================
    // 4. SUBMIT DRAFT FOR MANAGER APPROVAL
    // =========================================================

    public async Task<ServiceResult<PurchaseRequestDto>>
        SubmitPurchaseRequestAsync(
            int purchaseRequestId,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        var request = await _dbContext.Set<PurchaseRequest>()
            .Include(pr => pr.Items)
            .FirstOrDefaultAsync(
                pr => pr.PurchaseRequestId == purchaseRequestId
                   && pr.CompanyId == companyId.Value,
                ct);

        if (request is null)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Purchase request was not found.",
                statusCode: 404);
        }

        if (request.Status != PurchaseRequestStatus.Draft)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Only draft purchase requests can be submitted.",
                statusCode: 409);
        }

        var validationError = await ValidateRequestForApprovalAsync(
            request,
            companyId.Value,
            ct);

        if (validationError is not null)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                validationError.Message,
                validationError.StatusCode);
        }

        request.Status = PurchaseRequestStatus.PendingApproval;

        await _dbContext.SaveChangesAsync(ct);

        return await GetPurchaseRequestByIdAsync(purchaseRequestId, ct);
    }

    // =========================================================
    // 5. MANAGER APPROVAL
    // Creates PurchaseOrder + PurchaseOrderItems in one transaction.
    // =========================================================

    public async Task<ServiceResult<PurchaseRequestDto>>
        ApprovePurchaseRequestAsync(
            int purchaseRequestId,
            ApprovePurchaseRequestDto dto,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        var userId = _tenantProvider.GetUserId();

        if (!companyId.HasValue || !userId.HasValue)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Tenant or user identity is missing.",
                statusCode: 401);
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                ct);

        try
        {
            var request = await _dbContext.Set<PurchaseRequest>()
                .Include(pr => pr.Items)
                .FirstOrDefaultAsync(
                    pr => pr.PurchaseRequestId == purchaseRequestId
                       && pr.CompanyId == companyId.Value,
                    ct);

            if (request is null)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "Purchase request was not found.",
                    statusCode: 404);
            }

            if (request.Status != PurchaseRequestStatus.PendingApproval)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "Only purchase requests waiting for approval can be approved.",
                    statusCode: 409);
            }

            var existingOrder = await _dbContext.Set<PurchaseOrder>()
                .AnyAsync(
                    po => po.CompanyId == companyId.Value
                       && po.PurchaseRequestId == purchaseRequestId,
                    ct);

            if (existingOrder)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "A purchase order already exists for this request.",
                    statusCode: 409);
            }

            if (request.Items.Count == 0)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "The purchase request contains no products.",
                    statusCode: 400);
            }

            var supplier = await _dbContext.Set<Supplier>()
                .FirstOrDefaultAsync(
                    s => s.SupplierId == request.SupplierId
                      && s.CompanyId == companyId.Value,
                    ct);

            if (supplier is null || !supplier.IsActive)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "The supplier is unavailable or inactive.",
                    statusCode: 409);
            }

            var warehouse = await _dbContext.Warehouses
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    w => w.WarehouseId == dto.WarehouseId
                      && w.CompanyId == companyId.Value,
                    ct);

            if (warehouse is null)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "Receiving warehouse was not found.",
                    statusCode: 404);
            }

            if (!warehouse.IsActive)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "Receiving warehouse is inactive.",
                    statusCode: 400);
            }

            var productIds = request.Items
                .Select(i => i.ProductId)
                .Distinct()
                .ToArray();

            var products = await _dbContext.Products
                .AsNoTracking()
                .Where(p =>
                    p.CompanyId == companyId.Value
                    && productIds.Contains(p.ProductId))
                .Select(p => new { p.ProductId, p.IsActive })
                .ToListAsync(ct);

            if (products.Count != productIds.Length)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "One or more requested products no longer exist.",
                    statusCode: 409);
            }

            if (products.Any(p => !p.IsActive))
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "The request contains an inactive product.",
                    statusCode: 409);
            }

            var offers = await _dbContext.Set<SupplierProduct>()
                .AsNoTracking()
                .Where(sp =>
                    sp.CompanyId == companyId.Value
                    && sp.SupplierId == request.SupplierId
                    && productIds.Contains(sp.ProductId))
                .ToDictionaryAsync(sp => sp.ProductId, ct);

            if (offers.Count != productIds.Length)
            {
                await transaction.RollbackAsync(ct);
                return ServiceResult<PurchaseRequestDto>.Failure(
                    "A current supplier price is missing for one or more requested products.",
                    statusCode: 409);
            }

            var now = DateTime.UtcNow;
            var orderDate = DateOnly.FromDateTime(now);
            var longestLeadTime = offers.Values.Max(o => o.LeadTimeDays);

            request.Status = PurchaseRequestStatus.Approved;
            request.DecidedByUserId = userId.Value;
            request.DecidedAt = now;
            request.RejectionReason = null;

            var purchaseOrder = new PurchaseOrder
            {
                CompanyId = companyId.Value,
                PurchaseRequestId = request.PurchaseRequestId,
                PurchaseRequest = request,
                SupplierId = supplier.SupplierId,
                WarehouseId = warehouse.WarehouseId,
                OrderDate = now,
                ExpectedDeliveryDate = orderDate.AddDays(longestLeadTime),
                ActualDeliveryDate = null,
                Status = PurchaseOrderStatus.Sent,
                CreatedByUserId = userId.Value
            };

            foreach (var requestItem in request.Items)
            {
                var offer = offers[requestItem.ProductId];

                purchaseOrder.Items.Add(new PurchaseOrderItem
                {
                    CompanyId = companyId.Value,
                    ProductId = requestItem.ProductId,
                    OrderedQty = requestItem.Quantity,
                    ReceivedQty = 0,
                    DamagedQty = 0,
                    UnitCost = offer.UnitCost
                });
            }

            _dbContext.Set<PurchaseOrder>().Add(purchaseOrder);

            await _dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);

            return ServiceResult<PurchaseRequestDto>.Failure(
                "The purchase request changed during approval. Reload and try again.",
                statusCode: 409);
        }
        catch (DbUpdateException ex)
            when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            await transaction.RollbackAsync(ct);

            return ServiceResult<PurchaseRequestDto>.Failure(
                "A purchase order has already been created for this request.",
                statusCode: 409);
        }
        catch (DbUpdateException ex)
            when (ServiceHelpers.IsForeignKeyViolation(ex))
        {
            await transaction.RollbackAsync(ct);

            return ServiceResult<PurchaseRequestDto>.Failure(
                "One of the related records is no longer available.",
                statusCode: 409);
        }

        return await GetPurchaseRequestByIdAsync(purchaseRequestId, ct);
    }

    // =========================================================
    // 6. MANAGER REJECTION
    // =========================================================

    public async Task<ServiceResult<PurchaseRequestDto>>
        RejectPurchaseRequestAsync(
            int purchaseRequestId,
            RejectPurchaseRequestDto dto,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        var userId = _tenantProvider.GetUserId();

        if (!companyId.HasValue || !userId.HasValue)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Tenant or user identity is missing.",
                statusCode: 401);
        }

        var reason = ServiceHelpers.NormalizeOptionalText(dto.RejectionReason);

        if (reason is null)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Rejection reason is required.",
                statusCode: 400);
        }

        if (reason.Length > 300)
        {
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Rejection reason cannot exceed 300 characters.",
                statusCode: 400);
        }

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                ct);

        var request = await _dbContext.Set<PurchaseRequest>()
            .FirstOrDefaultAsync(
                pr => pr.PurchaseRequestId == purchaseRequestId
                   && pr.CompanyId == companyId.Value,
                ct);

        if (request is null)
        {
            await transaction.RollbackAsync(ct);
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Purchase request was not found.",
                statusCode: 404);
        }

        if (request.Status != PurchaseRequestStatus.PendingApproval)
        {
            await transaction.RollbackAsync(ct);
            return ServiceResult<PurchaseRequestDto>.Failure(
                "Only purchase requests waiting for approval can be rejected.",
                statusCode: 409);
        }

        request.Status = PurchaseRequestStatus.Rejected;
        request.RejectionReason = reason;
        request.DecidedByUserId = userId.Value;
        request.DecidedAt = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await GetPurchaseRequestByIdAsync(purchaseRequestId, ct);
    }

    // =========================================================
    // PRIVATE VALIDATION
    // =========================================================

    private async Task<ValidationFailure?> ValidateRequestForApprovalAsync(
        PurchaseRequest request,
        int companyId,
        CancellationToken ct)
    {
        if (request.Items.Count == 0)
        {
            return new ValidationFailure(
                "The purchase request contains no products.",
                400);
        }

        var supplier = await _dbContext.Set<Supplier>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.SupplierId == request.SupplierId
                  && s.CompanyId == companyId,
                ct);

        if (supplier is null || !supplier.IsActive)
        {
            return new ValidationFailure(
                "The supplier is unavailable or inactive.",
                409);
        }

        var productIds = request.Items
            .Select(i => i.ProductId)
            .Distinct()
            .ToArray();

        var products = await _dbContext.Products
            .AsNoTracking()
            .Where(p =>
                p.CompanyId == companyId
                && productIds.Contains(p.ProductId))
            .Select(p => new { p.ProductId, p.IsActive })
            .ToListAsync(ct);

        if (products.Count != productIds.Length)
        {
            return new ValidationFailure(
                "One or more requested products no longer exist.",
                409);
        }

        if (products.Any(p => !p.IsActive))
        {
            return new ValidationFailure(
                "The request contains an inactive product.",
                409);
        }

        var offeredProductIds = await _dbContext.Set<SupplierProduct>()
            .AsNoTracking()
            .Where(sp =>
                sp.CompanyId == companyId
                && sp.SupplierId == request.SupplierId
                && productIds.Contains(sp.ProductId))
            .Select(sp => sp.ProductId)
            .Distinct()
            .ToListAsync(ct);

        if (offeredProductIds.Count != productIds.Length)
        {
            return new ValidationFailure(
                "A current supplier price is missing for one or more requested products.",
                409);
        }

        return null;
    }

    // =========================================================
    // PRIVATE QUERY + DTO MAPPING
    // =========================================================

    private IQueryable<PurchaseRequest> BuildDetailsQuery()
    {
        return _dbContext.Set<PurchaseRequest>()
            .AsNoTracking()
            .Include(pr => pr.Supplier)
            .Include(pr => pr.CreatedByUser)
            .Include(pr => pr.DecidedByUser)
            .Include(pr => pr.Items)
                .ThenInclude(item => item.Product);
    }

    private async Task<IReadOnlyList<PurchaseRequestDto>> MapToDtosAsync(
        IReadOnlyCollection<PurchaseRequest> requests,
        int companyId,
        CancellationToken ct)
    {
        if (requests.Count == 0)
        {
            return Array.Empty<PurchaseRequestDto>();
        }

        var english = _language.IsEnglish;

        var requestIds = requests
            .Select(pr => pr.PurchaseRequestId)
            .ToArray();

        var orderRows = await _dbContext.Set<PurchaseOrder>()
            .AsNoTracking()
            .Where(po =>
                po.CompanyId == companyId
                && requestIds.Contains(po.PurchaseRequestId))
            .Select(po => new
            {
                po.PurchaseRequestId,
                po.PurchaseOrderId
            })
            .ToListAsync(ct);

        var orderByRequest = orderRows.ToDictionary(
            x => x.PurchaseRequestId,
            x => x.PurchaseOrderId);

        return requests.Select(pr => new PurchaseRequestDto
        {
            PurchaseRequestId = pr.PurchaseRequestId,

            SupplierId = pr.SupplierId,
            SupplierName = NameLocalizer.Resolve(pr.Supplier?.Name, pr.Supplier?.NameEn, english),

            RecommendationId = pr.RecommendationId,

            Status = pr.Status.ToString(),
            Notes = pr.Notes,
            RejectionReason = pr.RejectionReason,

            CreatedByUserId = pr.CreatedByUserId,
            CreatedByUserName = pr.CreatedByUser?.FullName,

            DecidedByUserId = pr.DecidedByUserId,
            DecidedByUserName = pr.DecidedByUser?.FullName,

            CreatedAt = pr.CreatedAt,
            DecidedAt = pr.DecidedAt,

            PurchaseOrderId = orderByRequest.TryGetValue(
                pr.PurchaseRequestId,
                out var purchaseOrderId)
                    ? purchaseOrderId
                    : null,

            Items = pr.Items
                .OrderBy(item => item.PurchaseRequestItemId)
                .Select(item => new PurchaseRequestItemDto
                {
                    PurchaseRequestItemId = item.PurchaseRequestItemId,
                    ProductId = item.ProductId,
                    ProductCode = item.Product?.Code ?? string.Empty,
                    ProductName = NameLocalizer.Resolve(item.Product?.Name, item.Product?.NameEn, english),
                    Quantity = item.Quantity
                })
                .ToList()
        }).ToList();
    }

    private sealed record ValidationFailure(string Message, int StatusCode);
}
