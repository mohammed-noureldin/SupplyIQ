namespace SupplyIQ.API.Entities.Purchasing;

/// <summary>
/// Entity for Table 11: SupplierProducts.
/// What a supplier sells: the price (UnitCost) and delivery time (LeadTimeDays) for one product.
/// It is the source of the "best supplier" choice in Recommendations, and of the UnitCost snapshot
/// copied into PurchaseOrderItems when an order is created.
/// Implements ITenantEntity, so AppDbContext filters it by CompanyId automatically
/// and stamps CompanyId on insert.
/// Mapped by SupplierProductConfiguration.
/// </summary>
public class SupplierProduct : ITenantEntity
{
    /// <summary>Primary key (INT IDENTITY).</summary>
    public int SupplierProductId { get; set; }

    /// <summary>
    /// Multi-tenant isolation key (FK to Companies), required by ITenantEntity.
    /// Auto-filtered and auto-stamped by AppDbContext.
    /// </summary>
    public int CompanyId { get; set; }

    /// <summary>
    /// FK to the supplier that sells the product.
    /// Unique together with ProductId: a supplier has only ONE price row per product.
    /// The FK alone does not check company ownership, so the service must validate it.
    /// </summary>
    public int SupplierId { get; set; }

    /// <summary>
    /// FK to the product being sold (Team 1 table, one-way dependency).
    /// The FK alone does not check company ownership, so the service must validate it.
    /// </summary>
    public int ProductId { get; set; }

    /// <summary>
    /// Current price per unit charged by this supplier (DECIMAL(18,2), DB CHECK: > 0).
    /// Copied into PurchaseOrderItems.UnitCost as a snapshot when an order is created,
    /// so changing it later never rewrites old orders.
    /// </summary>
    public decimal UnitCost { get; set; }

    /// <summary>
    /// Delivery time in days (DB CHECK: >= 0, where 0 means same-day delivery).
    /// Used to calculate PurchaseOrder.ExpectedDeliveryDate (OrderDate + the longest LeadTimeDays in the order)
    /// and to compare suppliers in the recommendation score.
    /// </summary>
    public int LeadTimeDays { get; set; }

    // Navigation properties

    /// <summary>The owning company (unidirectional navigation).</summary>
    public Company Company { get; set; } = null!;

    /// <summary>The supplier that sells the product.</summary>
    public Supplier Supplier { get; set; } = null!;

    /// <summary>The product being sold (Team 1 table, one-way dependency).</summary>
    public Product Product { get; set; } = null!;
}