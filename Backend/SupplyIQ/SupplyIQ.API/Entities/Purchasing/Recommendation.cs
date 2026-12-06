using SupplyIQ.API.Entities.Purchasing.Enums;

namespace SupplyIQ.API.Entities.Purchasing;

/// <summary>
/// Entity for Table 12: Recommendations.
/// A reorder recommendation calculated for one product: the suggested quantity, the suggested supplier,
/// the numbers behind the calculation (average daily usage, days until stockout, supplier score),
/// and a human-readable reason so every result can be explained.
/// Implements ITenantEntity, so AppDbContext filters it by CompanyId automatically
/// and stamps CompanyId on insert.
/// Mapped by RecommendationConfiguration.
/// </summary>
public class Recommendation : ITenantEntity
{
    /// <summary>Primary key (INT IDENTITY).</summary>
    public int RecommendationId { get; set; }

    /// <summary>
    /// Multi-tenant isolation key (FK to Companies), required by ITenantEntity.
    /// Auto-filtered and auto-stamped by AppDbContext.
    /// </summary>
    public int CompanyId { get; set; }

    /// <summary>
    /// FK to the product this recommendation is about (Team 1 table, one-way dependency).
    /// Only ONE Open recommendation per product per company (filtered unique index).
    /// </summary>
    public int ProductId { get; set; }

    /// <summary>
    /// Suggested order quantity (DB CHECK: > 0).
    /// Calculated as MinStockLevel + ceil(AvgDailyUsage x (LeadTimeDays + 7)) - current stock, minimum 0 before saving
    /// (a recommendation with 0 is not stored because of the CHECK).
    /// </summary>
    public int SuggestedQuantity { get; set; }

    /// <summary>
    /// Optional FK to the best supplier chosen by the supplier score.
    /// NULL when no supplier sells this product.
    /// </summary>
    public int? SuggestedSupplierId { get; set; }

    /// <summary>
    /// Average daily consumption (DECIMAL(18,2)): sum of OUT movements in the last 30 days / 30.
    /// TRANSFER movements are excluded because they only move stock, they do not consume it.
    /// </summary>
    public decimal AvgDailyUsage { get; set; }

    /// <summary>
    /// Estimated days until the product runs out (DECIMAL(9,1)):
    /// total stock across all warehouses / AvgDailyUsage.
    /// </summary>
    public decimal DaysUntilStockout { get; set; }

    /// <summary>
    /// Score of the suggested supplier out of 100 (DECIMAL(5,2)), combining price,
    /// on-time delivery and damage rate. NULL when no supplier was suggested.
    /// </summary>
    public decimal? SupplierScore { get; set; }

    /// <summary>
    /// Human-readable explanation of why this quantity and supplier were suggested (NOT NULL, max 300 chars).
    /// Always filled by the recommendation service.
    /// </summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>
    /// Recommendation state, stored as a readable string ("Open", "Approved", "Dismissed").
    /// New recommendations start as Open.
    /// </summary>
    public RecommendationStatus Status { get; set; } = RecommendationStatus.Open;

    /// <summary>
    /// When the recommendation was calculated (UTC). Defaults to now on the C# side;
    /// the SQL default GETUTCDATE() is only a fallback for direct SQL inserts.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties

    /// <summary>The owning company (unidirectional navigation).</summary>
    public Company Company { get; set; } = null!;

    /// <summary>The product this recommendation is about (Team 1 table, one-way dependency).</summary>
    public Product Product { get; set; } = null!;

    /// <summary>The suggested supplier, or NULL when none was found.</summary>
    public Supplier? SuggestedSupplier { get; set; }
}