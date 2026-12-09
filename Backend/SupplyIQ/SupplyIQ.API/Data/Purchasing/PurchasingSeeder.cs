using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Entities.Enums;
using SupplyIQ.API.Entities.Purchasing;
using SupplyIQ.API.Entities.Purchasing.Enums;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Data.Purchasing;

/// <summary>
/// Team 2 demo data for tables 10-18 (Development only).
/// Runs as a separate step with its own guard ("does this company already have suppliers?"),
/// so it is safe on every startup and never creates duplicates.
/// Every read/write goes through an AppDbContext created with a fixed tenant,
/// so the global query filter and CompanyId stamping work as in a real request.
/// Receipts are NOT seeded: a receipt must create an IN StockMovement through IStockService.
/// </summary>
public static class PurchasingSeeder
{
    private const string DemoCompanyEmail = "demo@supplyiq.local";
    private const string NileCompanyEmail = "nile@supplyiq.local";

    public static async Task SeedPurchasingDemoDataAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<AppDbContext>>();

        // Companies is not a tenant table (it IS the tenant), so it needs no filter bypass.
        await using var lookup = new AppDbContext(options);
        var demoId = await lookup.Companies
            .Where(c => c.Email == DemoCompanyEmail).Select(c => (int?)c.CompanyId).FirstOrDefaultAsync();
        var nileId = await lookup.Companies
            .Where(c => c.Email == NileCompanyEmail).Select(c => (int?)c.CompanyId).FirstOrDefaultAsync();

        // Team 1 demo data not seeded yet: nothing to attach to.
        if (demoId is null) return;

        await SeedDemoCorpAsync(options, demoId.Value);

        if (nileId is not null)
            await SeedNileAsync(options, nileId.Value);
    }

    // =====================================================================
    // Company 1: SupplyIQ Demo Corp (full purchasing cycle sample)
    // =====================================================================
    private static async Task SeedDemoCorpAsync(DbContextOptions<AppDbContext> options, int companyId)
    {
        await using var db = new AppDbContext(options, new SeedTenantProvider(companyId));

        if (await db.Set<Supplier>().AnyAsync()) return; // idempotency guard

        var now = DateTime.UtcNow;

        var products = await db.Products.ToDictionaryAsync(p => p.Code);
        // الوصول للمخزن بالاسم الإنجليزي أو العربي، عشان السيدر يشتغل قبل وبعد الداتا بلغتين.
        var mainWarehouse = await db.Warehouses.FirstOrDefaultAsync(
                w => w.NameEn == "Main Warehouse" || w.Name == "Main Warehouse")
            ?? throw new InvalidOperationException("Purchasing seed: 'Main Warehouse' not found. Run the base demo seed first.");
        var manager = await db.Users.FirstOrDefaultAsync(u => u.Email == "manager@demo.supplyiq.local")
            ?? throw new InvalidOperationException("Purchasing seed: demo manager not found.");
        var buyer = await db.Users.FirstOrDefaultAsync(u => u.Email == "buyer@demo.supplyiq.local")
            ?? throw new InvalidOperationException("Purchasing seed: demo buyer not found.");

        Product P(string code) => products.TryGetValue(code, out var p)
            ? p
            : throw new InvalidOperationException($"Purchasing seed: product '{code}' not found.");

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            // ---- Table 10: Suppliers
            var delta = new Supplier
            {
                Name = "دلتا تك للتوزيع",
                NameEn = "Delta Tech Distribution",
                Phone = "+20 2 2555 0101",
                Email = "sales@delta-tech.example",
                IsActive = true
            };
            var cairoOffice = new Supplier
            {
                Name = "القاهرة لمستلزمات المكاتب",
                NameEn = "Cairo Office Depot",
                Phone = "+20 2 2555 0102",
                Email = "orders@cairo-office.example",
                IsActive = true
            };
            var nileWholesale = new Supplier
            {
                Name = "النيل للتجارة بالجملة",
                NameEn = "Nile Wholesale Trading",
                Phone = "+20 2 2555 0103",
                Email = "b2b@nile-wholesale.example",
                IsActive = true
            };
            db.Set<Supplier>().AddRange(delta, cairoOffice, nileWholesale);
            await db.SaveChangesAsync();

            // ---- Table 11: SupplierProducts (two suppliers per product)
            var supplierProducts = new List<SupplierProduct>
            {
                SP(delta, P("ELC-001"), 17.80m, 5),  SP(nileWholesale, P("ELC-001"), 16.90m, 9),
                SP(delta, P("ELC-002"), 68.00m, 7),  SP(nileWholesale, P("ELC-002"), 71.50m, 4),
                SP(delta, P("ELC-003"), 5.90m, 4),   SP(nileWholesale, P("ELC-003"), 5.50m, 8),
                SP(cairoOffice, P("OFF-001"), 24.00m, 3), SP(nileWholesale, P("OFF-001"), 25.50m, 6),
                SP(cairoOffice, P("OFF-002"), 9.80m, 3),  SP(nileWholesale, P("OFF-002"), 10.60m, 5),
            };
            db.Set<SupplierProduct>().AddRange(supplierProducts);
            await db.SaveChangesAsync();

            // نص السبب في التوصية نص واحد متسجل وقت الإنشاء (مش بيتقلب مع اللغة)،
            // فبنستخدم الاسم الإنجليزي عشان الجملة تفضل مفهومة بالكامل.
            var supplierNames = new Dictionary<int, string>
            {
                [delta.SupplierId] = delta.NameEn ?? delta.Name,
                [cairoOffice.SupplierId] = cairoOffice.NameEn ?? cairoOffice.Name,
                [nileWholesale.SupplierId] = nileWholesale.NameEn ?? nileWholesale.Name
            };

            // ---- Table 12: Recommendations (computed from real seeded stock + OUT history)
            var since = now.AddDays(-30);
            var outLast30 = await db.StockMovements
                .Where(m => m.MovementType == MovementType.OUT && m.MovementDate >= since)
                .GroupBy(m => m.ProductId)
                .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.Quantity) })
                .ToDictionaryAsync(x => x.ProductId, x => x.Qty);
            var onHand = await db.StockBalances
                .GroupBy(b => b.ProductId)
                .Select(g => new { ProductId = g.Key, Qty = g.Sum(x => x.QuantityOnHand) })
                .ToDictionaryAsync(x => x.ProductId, x => x.Qty);

            var recommendations = new List<Recommendation>();
            foreach (var product in products.Values.OrderBy(p => p.Code))
            {
                var stock = onHand.GetValueOrDefault(product.ProductId);
                var used = outLast30.GetValueOrDefault(product.ProductId);
                if (stock >= product.MinStockLevel || used <= 0) continue;

                var best = supplierProducts
                    .Where(sp => sp.ProductId == product.ProductId)
                    .OrderBy(sp => sp.UnitCost).FirstOrDefault();
                if (best is null) continue;

                var avgDaily = Math.Round(used / 30m, 2);
                var daysLeft = Math.Round(stock / avgDaily, 1);
                var suggested = Math.Max(1,
                    product.MinStockLevel + (int)Math.Ceiling(avgDaily * (best.LeadTimeDays + 7)) - stock);

                recommendations.Add(new Recommendation
                {
                    ProductId = product.ProductId,
                    SuggestedQuantity = suggested,
                    SuggestedSupplierId = best.SupplierId,
                    AvgDailyUsage = avgDaily,
                    DaysUntilStockout = daysLeft,
                    SupplierScore = null, // no delivery history yet, so no honest score
                    Reason = $"Avg usage {avgDaily:0.00}/day over the last 30 days, about {daysLeft:0.0} days until stockout, " +
                             $"below the minimum level of {product.MinStockLevel}. Lowest cost: {supplierNames[best.SupplierId]} " +
                             $"({best.UnitCost:0.00}, lead time {best.LeadTimeDays}d).",
                    Status = RecommendationStatus.Open,
                    CreatedAt = now.AddHours(-3)
                });
            }
            db.Set<Recommendation>().AddRange(recommendations);
            await db.SaveChangesAsync();

            // ---- Tables 13-14: PurchaseRequests

            // PR1: waiting for the manager
            var pr1 = new PurchaseRequest
            {
                SupplierId = delta.SupplierId,
                Status = PurchaseRequestStatus.PendingApproval,
                Notes = "Restock mice and patch cables ahead of the Q1 rollout",
                CreatedByUserId = buyer.Id,
                CreatedAt = now.AddDays(-2),
                Items =
                {
                    new PurchaseRequestItem { ProductId = P("ELC-001").ProductId, Quantity = 20 },
                    new PurchaseRequestItem { ProductId = P("ELC-003").ProductId, Quantity = 30 }
                }
            };

            // PR2: rejected by the manager, with a reason
            var pr2 = new PurchaseRequest
            {
                SupplierId = cairoOffice.SupplierId,
                Status = PurchaseRequestStatus.Rejected,
                Notes = "Bulk paper order",
                RejectionReason = "Quantity too high for current storage; resubmit with 30 boxes.",
                CreatedByUserId = buyer.Id,
                DecidedByUserId = manager.Id,
                CreatedAt = now.AddDays(-6),
                DecidedAt = now.AddDays(-5),
                Items = { new PurchaseRequestItem { ProductId = P("OFF-001").ProductId, Quantity = 60 } }
            };
            db.Set<PurchaseRequest>().AddRange(pr1, pr2);

            // PR3 + PO: approved from the thermal-label recommendation; order is Sent, ready to receive
            var labelRec = recommendations.FirstOrDefault(r => r.ProductId == P("OFF-002").ProductId);
            if (labelRec is not null)
            {
                var sp = supplierProducts.First(x => x.SupplierId == labelRec.SuggestedSupplierId && x.ProductId == labelRec.ProductId);
                labelRec.Status = RecommendationStatus.Approved;

                var orderDate = now.AddDays(-1);
                var pr3 = new PurchaseRequest
                {
                    SupplierId = sp.SupplierId,
                    RecommendationId = labelRec.RecommendationId,
                    Status = PurchaseRequestStatus.Approved,
                    Notes = "Generated from recommendation",
                    CreatedByUserId = manager.Id,
                    DecidedByUserId = manager.Id,
                    CreatedAt = orderDate.AddHours(-2),
                    DecidedAt = orderDate.AddHours(-1),
                    Items = { new PurchaseRequestItem { ProductId = labelRec.ProductId, Quantity = labelRec.SuggestedQuantity } }
                };
                db.Set<PurchaseRequest>().Add(pr3);

                db.Set<PurchaseOrder>().Add(new PurchaseOrder
                {
                    PurchaseRequest = pr3,
                    SupplierId = sp.SupplierId,
                    WarehouseId = mainWarehouse.WarehouseId,
                    OrderDate = orderDate,
                    ExpectedDeliveryDate = DateOnly.FromDateTime(orderDate.AddDays(sp.LeadTimeDays)),
                    Status = PurchaseOrderStatus.Sent,
                    CreatedByUserId = manager.Id,
                    Items =
                    {
                        new PurchaseOrderItem
                        {
                            ProductId = labelRec.ProductId,
                            OrderedQty = labelRec.SuggestedQuantity,
                            UnitCost = sp.UnitCost // snapshot of the price at order time
                        }
                    }
                });
            }

            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    // =====================================================================
    // Company 2: Nile Trade Co (one supplier, only to prove tenant isolation)
    // =====================================================================
    private static async Task SeedNileAsync(DbContextOptions<AppDbContext> options, int companyId)
    {
        await using var db = new AppDbContext(options, new SeedTenantProvider(companyId));

        if (await db.Set<Supplier>().AnyAsync()) return;

        var product = await db.Products.FirstOrDefaultAsync(p => p.Code == "NIL-001");
        if (product is null) return;

        var supplier = new Supplier
        {
            Name = "الإسكندرية لمستلزمات التغليف",
            NameEn = "Alex Packaging Supplies",
            Phone = "+20 3 555 0199",
            Email = "sales@alex-packaging.example",
            IsActive = true
        };
        db.Set<Supplier>().Add(supplier);
        await db.SaveChangesAsync();

        db.Set<SupplierProduct>().Add(new SupplierProduct
        {
            SupplierId = supplier.SupplierId,
            ProductId = product.ProductId,
            UnitCost = 8.90m,
            LeadTimeDays = 6
        });
        await db.SaveChangesAsync();
    }

    private static SupplierProduct SP(Supplier supplier, Product product, decimal unitCost, int leadTimeDays) => new()
    {
        SupplierId = supplier.SupplierId,
        ProductId = product.ProductId,
        UnitCost = unitCost,
        LeadTimeDays = leadTimeDays
    };

    /// <summary>Fixed-tenant provider so the seed context behaves like an authenticated request for one company.</summary>
    private sealed class SeedTenantProvider : ITenantProvider
    {
        private readonly int _companyId;
        public SeedTenantProvider(int companyId) => _companyId = companyId;
        public int? GetCompanyId() => _companyId;
        public int? GetUserId() => null;
    }
}