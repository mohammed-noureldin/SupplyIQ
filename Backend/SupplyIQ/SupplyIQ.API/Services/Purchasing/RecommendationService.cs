
using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Common;
using SupplyIQ.API.Data;
using SupplyIQ.API.DTOs.Recommendations;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Entities.Enums;
using SupplyIQ.API.Entities.Purchasing;
using SupplyIQ.API.Entities.Purchasing.Enums;
using SupplyIQ.API.Localization;

namespace SupplyIQ.API.Services;

public class RecommendationService : IRecommendationService
{
    private readonly AppDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly ILanguageContext _language;

    public RecommendationService(
        AppDbContext dbContext,
        ITenantProvider tenantProvider,
        ILanguageContext language)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _language = language;
    }

    // =========================================================
    // 1. GET ALL RECOMMENDATIONS
    // =========================================================

    public async Task<ServiceResult<PagedResult<RecommendationDto>>>
        GetRecommendationsAsync(
            string? status = null,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<PagedResult<RecommendationDto>>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        RecommendationStatus? parsedStatus = null;

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<RecommendationStatus>(
                    status.Trim(), true, out var parsed)
                || !Enum.IsDefined(typeof(RecommendationStatus), parsed))
            {
                return ServiceResult<PagedResult<RecommendationDto>>.Failure(
                    "Invalid recommendation status.",
                    statusCode: 400);
            }

            parsedStatus = parsed;
        }

        var (normalizedPage, normalizedPageSize) =
            ServiceHelpers.NormalizePagination(page, pageSize);

        var query = _dbContext.Set<Recommendation>()
            .AsNoTracking()
            .Where(r => r.CompanyId == companyId.Value)
            .Include(r => r.Product)
            .Include(r => r.SuggestedSupplier)
            .AsQueryable();

        if (parsedStatus.HasValue)
        {
            query = query.Where(r => r.Status == parsedStatus.Value);
        }

        var totalCount = await query.CountAsync(ct);

        var recommendations = await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.RecommendationId)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        var items = await MapToDtosAsync(
            recommendations,
            companyId.Value,
            ct);

        var result = new PagedResult<RecommendationDto>
        {
            Items = items,
            Page = normalizedPage,
            PageSize = normalizedPageSize,
            TotalCount = totalCount
        };

        return ServiceResult<PagedResult<RecommendationDto>>.Success(result);
    }

    // =========================================================
    // 2. GET RECOMMENDATION BY ID
    // =========================================================

    public async Task<ServiceResult<RecommendationDto>>
        GetRecommendationByIdAsync(
            int recommendationId,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        var recommendation = await _dbContext.Set<Recommendation>()
            .AsNoTracking()
            .Include(r => r.Product)
            .Include(r => r.SuggestedSupplier)
            .FirstOrDefaultAsync(
                r => r.RecommendationId == recommendationId
                  && r.CompanyId == companyId.Value,
                ct);

        if (recommendation is null)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Recommendation was not found.",
                statusCode: 404);
        }

        var result = await MapToDtosAsync(
            new List<Recommendation> { recommendation },
            companyId.Value,
            ct);

        return ServiceResult<RecommendationDto>.Success(result[0]);
    }

    // =========================================================
    // 3. GENERATE RECOMMENDATIONS
    // =========================================================

    public async Task<ServiceResult<RecommendationGenerationResultDto>>
        GenerateRecommendationsAsync(
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<RecommendationGenerationResultDto>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        var now = DateTime.UtcNow;
        var since = now.AddDays(-30);

        // Active products belonging to the current company.
        var products = await _dbContext.Products
            .AsNoTracking()
            .Where(p =>
                p.CompanyId == companyId.Value
                && p.IsActive)
            .ToListAsync(ct);

        // Total stock across ALL warehouses.
        var stockTotals = await _dbContext.StockBalances
            .AsNoTracking()
            .Where(b => b.CompanyId == companyId.Value)
            .GroupBy(b => b.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Quantity = g.Sum(x => x.QuantityOnHand)
            })
            .ToDictionaryAsync(
                x => x.ProductId,
                x => x.Quantity,
                ct);

        // Consumption: OUT movements in the last 30 days.
        // TRANSFER and IN are intentionally excluded.
        var usageTotals = await _dbContext.StockMovements
            .AsNoTracking()
            .Where(m =>
                m.CompanyId == companyId.Value
                && m.MovementType == MovementType.OUT
                && m.MovementDate >= since
                && m.MovementDate <= now)
            .GroupBy(m => m.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                UsedQuantity = g.Sum(x => x.Quantity)
            })
            .ToDictionaryAsync(
                x => x.ProductId,
                x => x.UsedQuantity,
                ct);

        // Active suppliers and their offers for each product.
        var offerRows = await (
            from sp in _dbContext.Set<SupplierProduct>().AsNoTracking()
            join s in _dbContext.Set<Supplier>().AsNoTracking()
                on sp.SupplierId equals s.SupplierId
            where sp.CompanyId == companyId.Value
                  && s.CompanyId == companyId.Value
                  && s.IsActive
            select new
            {
                sp.ProductId,
                sp.SupplierId,
                SupplierName = s.Name,
                sp.UnitCost,
                sp.LeadTimeDays
            }
        ).ToListAsync(ct);

        var offers = offerRows.Select(x => new SupplierOffer(
            x.ProductId,
            x.SupplierId,
            x.SupplierName,
            x.UnitCost,
            x.LeadTimeDays
        )).ToList();

        var offersByProduct = offers
            .GroupBy(o => o.ProductId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // Historical supplier performance.
        var purchaseOrders = await _dbContext.Set<PurchaseOrder>()
            .AsNoTracking()
            .Include(po => po.Items)
            .Where(po => po.CompanyId == companyId.Value)
            .ToListAsync(ct);

        var supplierPerformance =
            BuildSupplierPerformance(purchaseOrders);

        // Quantities already ordered and awaiting delivery (Sent or PartiallyReceived POs).
        var onOrderByProduct = purchaseOrders
            .Where(po =>
                po.Status == PurchaseOrderStatus.Sent
                || po.Status == PurchaseOrderStatus.PartiallyReceived)
            .SelectMany(po => po.Items)
            .GroupBy(item => item.ProductId)
            .ToDictionary(
                g => g.Key,
                g => g.Sum(item => Math.Max(0, item.OrderedQty - item.ReceivedQty)));

        // Existing OPEN recommendations.
        // The database also enforces one OPEN recommendation per product.
        var existingOpenIds = await _dbContext.Set<Recommendation>()
            .AsNoTracking()
            .Where(r =>
                r.CompanyId == companyId.Value
                && r.Status == RecommendationStatus.Open)
            .Select(r => r.ProductId)
            .ToListAsync(ct);

        var existingOpenProducts = existingOpenIds.ToHashSet();

        var newRecommendations = new List<Recommendation>();
        var skippedExistingCount = 0;

        foreach (var product in products)
        {
            if (!offersByProduct.TryGetValue(
                    product.ProductId, out var productOffers))
            {
                continue;
            }

            if (productOffers.Count == 0)
            {
                continue;
            }

            var currentStock =
                stockTotals.GetValueOrDefault(product.ProductId, 0);

            var onOrderQty =
                onOrderByProduct.GetValueOrDefault(product.ProductId, 0);

            var effectiveStock = currentStock + onOrderQty;

            var usedQuantity =
                usageTotals.GetValueOrDefault(product.ProductId, 0);

            var avgDailyUsage = usedQuantity / 30m;

            var daysUntilStockout = avgDailyUsage > 0
                ? currentStock / avgDailyUsage
                : 0m;

            var effectiveDaysUntilStockout = avgDailyUsage > 0
                ? effectiveStock / avgDailyUsage
                : 0m;

            // Compare supplier offers.
            var minimumCost = productOffers.Min(o => o.UnitCost);

            var rankedOffers = productOffers
                .Select(offer =>
                {
                    supplierPerformance.TryGetValue(
                        offer.SupplierId,
                        out var performance);

                    var score = CalculateSupplierScore(
                        minimumCost,
                        offer,
                        performance);

                    return new RankedSupplier(offer, score);
                })
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Offer.LeadTimeDays)
                .ToList();

            var best = rankedOffers[0];

            // Reorder rules (count stock already on open purchase orders).
            var lowStock = effectiveStock <= product.MinStockLevel;

            var nearStockout =
                avgDailyUsage > 0
                && effectiveDaysUntilStockout < best.Offer.LeadTimeDays;

            if (!lowStock && !nearStockout)
            {
                continue;
            }

            // Suggested quantity:
            // MinStockLevel + daily usage * (LeadTime + 7 days) - effective stock.
            var rawQuantity = decimal.Ceiling(
                product.MinStockLevel
                + avgDailyUsage * (best.Offer.LeadTimeDays + 7)
                - effectiveStock);

            if (rawQuantity <= 0)
            {
                continue;
            }

            // Skip if an OPEN recommendation already exists.
            if (existingOpenProducts.Contains(product.ProductId))
            {
                skippedExistingCount++;
                continue;
            }

            var suggestedQuantity = (int)Math.Clamp(
                rawQuantity,
                1m,
                int.MaxValue);

            var onOrderNote = onOrderQty > 0
                ? $" (قيد التوريد {onOrderQty}، الإجمالي المتاح {effectiveStock})"
                : string.Empty;

            var reason = nearStockout
                ? $"الرصيد {currentStock}{onOrderNote} يكفي {effectiveDaysUntilStockout:0.0} يوماً فقط، أقل من مدة التوريد ({best.Offer.LeadTimeDays} أيام)"
                : $"الرصيد {currentStock}{onOrderNote} أقل من أو يساوي حد إعادة الطلب ({product.MinStockLevel})";

            if (reason.Length > 300)
            {
                reason = reason[..300];
            }

            newRecommendations.Add(new Recommendation
            {
                CompanyId = companyId.Value,
                ProductId = product.ProductId,

                SuggestedQuantity = suggestedQuantity,

                SuggestedSupplierId = best.Offer.SupplierId,

                AvgDailyUsage = Math.Round(
                    avgDailyUsage, 2, MidpointRounding.AwayFromZero),

                DaysUntilStockout = Math.Round(
                    daysUntilStockout, 1, MidpointRounding.AwayFromZero),

                SupplierScore = best.Score,

                Reason = reason,

                Status = RecommendationStatus.Open,

                CreatedAt = now
            });
        }

        // Save all new recommendations in one SaveChanges operation.
        if (newRecommendations.Count > 0)
        {
            _dbContext.Set<Recommendation>()
                .AddRange(newRecommendations);

            try
            {
                await _dbContext.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
                when (ServiceHelpers.IsUniqueConstraintViolation(ex))
            {
                return ServiceResult<RecommendationGenerationResultDto>.Failure(
                    "Another request generated an open recommendation for one of these products. Refresh and try again.",
                    statusCode: 409);
            }
        }

        // Reload with navigation properties for the response.
        var createdIds = newRecommendations
            .Select(r => r.RecommendationId)
            .ToArray();

        var createdEntities = createdIds.Length == 0
            ? new List<Recommendation>()
            : await _dbContext.Set<Recommendation>()
                .AsNoTracking()
                .Include(r => r.Product)
                .Include(r => r.SuggestedSupplier)
                .Where(r =>
                    r.CompanyId == companyId.Value
                    && createdIds.Contains(r.RecommendationId))
                .ToListAsync(ct);

        var createdDtos = await MapToDtosAsync(
            createdEntities,
            companyId.Value,
            ct);

        var response = new RecommendationGenerationResultDto
        {
            CreatedCount = createdDtos.Count,
            SkippedExistingCount = skippedExistingCount,
            GeneratedAtUtc = now,
            CreatedRecommendations = createdDtos
        };

        return ServiceResult<RecommendationGenerationResultDto>.Success(
            response);
    }

    // =========================================================
    // 4. APPROVE RECOMMENDATION
    // Creates:
    // Recommendation -> Approved
    // PurchaseRequest -> Approved
    // PurchaseOrder -> Sent
    // =========================================================

    public async Task<ServiceResult<RecommendationDto>>
        ApproveRecommendationAsync(
            int recommendationId,
            ApproveRecommendationDto dto,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();
        var userId = _tenantProvider.GetUserId();

        if (!companyId.HasValue || !userId.HasValue)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Tenant or user identity is missing.",
                statusCode: 401);
        }

        var recommendation = await _dbContext.Set<Recommendation>()
            .FirstOrDefaultAsync(r =>
                r.RecommendationId == recommendationId
                && r.CompanyId == companyId.Value,
                ct);

        if (recommendation is null)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Recommendation was not found.",
                statusCode: 404);
        }

        if (recommendation.Status != RecommendationStatus.Open)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Only OPEN recommendations can be approved.",
                statusCode: 409);
        }

        var existingRequest = await _dbContext.Set<PurchaseRequest>()
            .AsNoTracking()
            .AnyAsync(pr =>
                pr.CompanyId == companyId.Value
                && pr.RecommendationId == recommendationId,
                ct);

        if (existingRequest)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "A purchase request already exists for this recommendation.",
                statusCode: 409);
        }

        if (!recommendation.SuggestedSupplierId.HasValue)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "No supplier is assigned to this recommendation.",
                statusCode: 409);
        }

        // Validate product belongs to the current company and is active.
        var product = await _dbContext.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p =>
                p.ProductId == recommendation.ProductId
                && p.CompanyId == companyId.Value,
                ct);

        if (product is null)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Product was not found.",
                statusCode: 404);
        }

        if (!product.IsActive)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Product is inactive.",
                statusCode: 400);
        }

        // Validate supplier.
        var supplier = await _dbContext.Set<Supplier>()
            .AsNoTracking()
            .FirstOrDefaultAsync(s =>
                s.SupplierId == recommendation.SuggestedSupplierId.Value
                && s.CompanyId == companyId.Value,
                ct);

        if (supplier is null || !supplier.IsActive)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "The suggested supplier is unavailable.",
                statusCode: 404);
        }

        // Revalidate the current supplier price and lead time.
        var offer = await _dbContext.Set<SupplierProduct>()
            .AsNoTracking()
            .FirstOrDefaultAsync(sp =>
                sp.CompanyId == companyId.Value
                && sp.SupplierId == supplier.SupplierId
                && sp.ProductId == recommendation.ProductId,
                ct);

        if (offer is null)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Supplier price is not registered for this product.",
                statusCode: 409);
        }

        // Validate receiving warehouse.
        var warehouse = await _dbContext.Warehouses
            .AsNoTracking()
            .FirstOrDefaultAsync(w =>
                w.WarehouseId == dto.WarehouseId
                && w.CompanyId == companyId.Value,
                ct);

        if (warehouse is null)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Receiving warehouse was not found.",
                statusCode: 404);
        }

        if (!warehouse.IsActive)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Receiving warehouse is inactive.",
                statusCode: 400);
        }

        var now = DateTime.UtcNow;
        var orderDate = DateOnly.FromDateTime(now);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(ct);

        try
        {
            // 1. Update recommendation.
            recommendation.Status = RecommendationStatus.Approved;

            // 2. Create an already-approved Purchase Request.
            // The manager is approving the recommendation directly.
            var purchaseRequest = new PurchaseRequest
            {
                CompanyId = companyId.Value,

                SupplierId = supplier.SupplierId,

                RecommendationId = recommendation.RecommendationId,

                Recommendation = recommendation,

                Status = PurchaseRequestStatus.Approved,

                Notes = "Generated from recommendation",

                CreatedByUserId = userId.Value,

                DecidedByUserId = userId.Value,

                CreatedAt = now,

                DecidedAt = now
            };

            purchaseRequest.Items.Add(new PurchaseRequestItem
            {
                CompanyId = companyId.Value,
                ProductId = recommendation.ProductId,
                Quantity = recommendation.SuggestedQuantity
            });

            // 3. Create Purchase Order.
            var purchaseOrder = new PurchaseOrder
            {
                CompanyId = companyId.Value,

                PurchaseRequest = purchaseRequest,

                SupplierId = supplier.SupplierId,

                WarehouseId = warehouse.WarehouseId,

                OrderDate = now,

                ExpectedDeliveryDate = orderDate.AddDays(
                    offer.LeadTimeDays),

                ActualDeliveryDate = null,

                Status = PurchaseOrderStatus.Sent,

                CreatedByUserId = userId.Value
            };

            // 4. Copy the supplier price as an order-time snapshot.
            purchaseOrder.Items.Add(new PurchaseOrderItem
            {
                CompanyId = companyId.Value,

                ProductId = recommendation.ProductId,

                OrderedQty = recommendation.SuggestedQuantity,

                ReceivedQty = 0,

                DamagedQty = 0,

                UnitCost = offer.UnitCost
            });

            _dbContext.Set<PurchaseRequest>().Add(purchaseRequest);
            _dbContext.Set<PurchaseOrder>().Add(purchaseOrder);

            // Everything is saved together.
            await _dbContext.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);

            return ServiceResult<RecommendationDto>.Failure(
                "The recommendation changed during approval. Reload and try again.",
                statusCode: 409);
        }
        catch (DbUpdateException ex)
            when (ServiceHelpers.IsUniqueConstraintViolation(ex))
        {
            await transaction.RollbackAsync(ct);

            return ServiceResult<RecommendationDto>.Failure(
                "This recommendation has already generated a purchase request.",
                statusCode: 409);
        }
        catch (DbUpdateException ex)
            when (ServiceHelpers.IsForeignKeyViolation(ex))
        {
            await transaction.RollbackAsync(ct);

            return ServiceResult<RecommendationDto>.Failure(
                "One of the related records is no longer available.",
                statusCode: 409);
        }

        return await GetRecommendationByIdAsync(
            recommendationId,
            ct);
    }

    // =========================================================
    // 5. DISMISS RECOMMENDATION
    // =========================================================

    public async Task<ServiceResult<RecommendationDto>>
        DismissRecommendationAsync(
            int recommendationId,
            CancellationToken ct = default)
    {
        var companyId = _tenantProvider.GetCompanyId();

        if (!companyId.HasValue)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Tenant context is missing.",
                statusCode: 401);
        }

        var recommendation = await _dbContext.Set<Recommendation>()
            .FirstOrDefaultAsync(r =>
                r.RecommendationId == recommendationId
                && r.CompanyId == companyId.Value,
                ct);

        if (recommendation is null)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Recommendation was not found.",
                statusCode: 404);
        }

        if (recommendation.Status != RecommendationStatus.Open)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "Only OPEN recommendations can be dismissed.",
                statusCode: 409);
        }

        recommendation.Status = RecommendationStatus.Dismissed;

        try
        {
            await _dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult<RecommendationDto>.Failure(
                "The recommendation changed during the operation.",
                statusCode: 409);
        }

        return await GetRecommendationByIdAsync(
            recommendationId,
            ct);
    }

    // =========================================================
    // 6. SUPPLIER PERFORMANCE
    // =========================================================

    private static Dictionary<int, SupplierPerformance>
        BuildSupplierPerformance(List<PurchaseOrder> orders)
    {
        var result = new Dictionary<int, SupplierPerformance>();

        foreach (var group in orders.GroupBy(o => o.SupplierId))
        {
            // Only fully received orders with an actual delivery date
            // participate in the on-time calculation.
            var completedOrders = group
                .Where(o =>
                    o.Status == PurchaseOrderStatus.FullyReceived
                    && o.ActualDeliveryDate.HasValue)
                .ToList();

            decimal? onTimeRate = null;

            if (completedOrders.Count > 0)
            {
                var onTimeCount = completedOrders.Count(o =>
                    o.ActualDeliveryDate!.Value
                    <= o.ExpectedDeliveryDate);

                onTimeRate =
                    (decimal)onTimeCount / completedOrders.Count * 100m;
            }

            // Defect rate uses received and damaged quantities.
            var items = group
                .SelectMany(o => o.Items)
                .ToList();

            var receivedQuantity = items.Sum(i => i.ReceivedQty);
            var damagedQuantity = items.Sum(i => i.DamagedQty);

            decimal? defectRate = receivedQuantity > 0
                ? (decimal)damagedQuantity / receivedQuantity * 100m
                : null;

            result[group.Key] = new SupplierPerformance(
                onTimeRate,
                defectRate);
        }

        return result;
    }

    // =========================================================
    // 7. SUPPLIER SCORING
    // =========================================================

    private static decimal CalculateSupplierScore(
        decimal minimumCost,
        SupplierOffer offer,
        SupplierPerformance? performance)
    {
        decimal weightedScore = 0;
        decimal totalWeight = 0;

        // Price: 50%
        weightedScore +=
            0.50m * (minimumCost / offer.UnitCost);

        totalWeight += 0.50m;

        // On-time delivery: 30%
        // Ignore this component if no delivery history exists.
        if (performance?.OnTimeRate is decimal onTime)
        {
            weightedScore +=
                0.30m * (onTime / 100m);

            totalWeight += 0.30m;
        }

        // Defect rate: 20%
        // Ignore this component if no received-quantity history exists.
        if (performance?.DefectRate is decimal defect)
        {
            var qualityScore =
                1m - Math.Min(defect / 100m, 1m);

            weightedScore +=
                0.20m * qualityScore;

            totalWeight += 0.20m;
        }

        return Math.Round(
            weightedScore / totalWeight * 100m,
            2,
            MidpointRounding.AwayFromZero);
    }

    // =========================================================
    // 8. MAP ENTITIES TO DTOs
    // =========================================================

    private async Task<IReadOnlyList<RecommendationDto>>
        MapToDtosAsync(
            IReadOnlyCollection<Recommendation> recommendations,
            int companyId,
            CancellationToken ct)
    {
        if (recommendations.Count == 0)
        {
            return Array.Empty<RecommendationDto>();
        }

        var english = _language.IsEnglish;

        var recommendationIds = recommendations
            .Select(r => r.RecommendationId)
            .ToArray();

        var productIds = recommendations
            .Select(r => r.ProductId)
            .Distinct()
            .ToArray();

        var supplierIds = recommendations
            .Where(r => r.SuggestedSupplierId.HasValue)
            .Select(r => r.SuggestedSupplierId!.Value)
            .Distinct()
            .ToArray();

        // Current total stock.
        var stockRows = await _dbContext.StockBalances
            .AsNoTracking()
            .Where(b =>
                b.CompanyId == companyId
                && productIds.Contains(b.ProductId))
            .GroupBy(b => b.ProductId)
            .Select(g => new
            {
                ProductId = g.Key,
                Quantity = g.Sum(x => x.QuantityOnHand)
            })
            .ToListAsync(ct);

        var stockByProduct = stockRows.ToDictionary(
            x => x.ProductId,
            x => x.Quantity);

        // Current supplier offer details.
        var offerRows = await _dbContext.Set<SupplierProduct>()
            .AsNoTracking()
            .Where(sp =>
                sp.CompanyId == companyId
                && productIds.Contains(sp.ProductId)
                && supplierIds.Contains(sp.SupplierId))
            .Select(sp => new
            {
                sp.ProductId,
                sp.SupplierId,
                sp.UnitCost,
                sp.LeadTimeDays
            })
            .ToListAsync(ct);

        var offerByPair = offerRows.ToDictionary(
            x => (x.ProductId, x.SupplierId));

        // Related Purchase Requests.
        var requestRows = await _dbContext.Set<PurchaseRequest>()
            .AsNoTracking()
            .Where(pr =>
                pr.CompanyId == companyId
                && pr.RecommendationId.HasValue
                && recommendationIds.Contains(pr.RecommendationId.Value))
            .Select(pr => new
            {
                RecommendationId = pr.RecommendationId!.Value,
                pr.PurchaseRequestId
            })
            .ToListAsync(ct);

        var requestByRecommendation = requestRows.ToDictionary(
            x => x.RecommendationId,
            x => x.PurchaseRequestId);

        var requestIds = requestRows
            .Select(x => x.PurchaseRequestId)
            .ToArray();

        // Related Purchase Orders.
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

        var result = recommendations.Select(r =>
        {
            SupplierProductSnapshot? offer = null;

            if (r.SuggestedSupplierId.HasValue
                && offerByPair.TryGetValue(
                    (r.ProductId, r.SuggestedSupplierId.Value),
                    out var foundOffer))
            {
                offer = new SupplierProductSnapshot(
                    foundOffer.UnitCost,
                    foundOffer.LeadTimeDays);
            }

            int? purchaseRequestId =
                requestByRecommendation.TryGetValue(
                    r.RecommendationId,
                    out var foundRequestId)
                    ? foundRequestId
                    : null;

            int? purchaseOrderId =
                purchaseRequestId.HasValue
                && orderByRequest.TryGetValue(
                    purchaseRequestId.Value,
                    out var foundOrderId)
                    ? foundOrderId
                    : null;

            return new RecommendationDto
            {
                RecommendationId = r.RecommendationId,

                ProductId = r.ProductId,

                ProductCode = r.Product.Code,

                ProductName = NameLocalizer.Resolve(r.Product.Name, r.Product.NameEn, english),

                CurrentStock =
                    stockByProduct.GetValueOrDefault(r.ProductId, 0),

                MinStockLevel = r.Product.MinStockLevel,

                SuggestedQuantity = r.SuggestedQuantity,

                SuggestedSupplierId = r.SuggestedSupplierId,

                SuggestedSupplierName = r.SuggestedSupplier is null
                    ? null
                    : NameLocalizer.Resolve(r.SuggestedSupplier.Name, r.SuggestedSupplier.NameEn, english),

                SuggestedUnitCost = offer?.UnitCost,

                SupplierLeadTimeDays = offer?.LeadTimeDays,

                AvgDailyUsage = r.AvgDailyUsage,

                DaysUntilStockout = r.AvgDailyUsage > 0
                    ? r.DaysUntilStockout
                    : null,

                SupplierScore = r.SupplierScore,

                Reason = r.Reason,

                Status = r.Status.ToString(),

                CreatedAt = r.CreatedAt,

                PurchaseRequestId = purchaseRequestId,

                PurchaseOrderId = purchaseOrderId
            };
        }).ToList();

        return result;
    }

    // =========================================================
    // PRIVATE DATA TYPES
    // =========================================================

    private sealed record SupplierOffer(
        int ProductId,
        int SupplierId,
        string SupplierName,
        decimal UnitCost,
        int LeadTimeDays);

    private sealed record RankedSupplier(
        SupplierOffer Offer,
        decimal Score);

    private sealed record SupplierPerformance(
        decimal? OnTimeRate,
        decimal? DefectRate);

    private sealed record SupplierProductSnapshot(
        decimal UnitCost,
        int LeadTimeDays);
}
