namespace SupplyIQ.API.Entities.Purchasing;

/// <summary>
/// Entity for Table 16: PurchaseOrderItems.
/// One line of a purchase order: one product, the quantity ordered, and the running totals
/// of received and damaged units across all partial deliveries.
/// Implements ITenantEntity, so AppDbContext filters it by CompanyId automatically.
/// Mapped by PurchaseOrderItemConfiguration.
/// </summary>
public class PurchaseOrderItem : ITenantEntity
{
    /// <summary>Primary key (INT IDENTITY).</summary>
    public int PurchaseOrderItemId { get; set; }

    /// <summary>Multi-tenant isolation key (FK to Companies), required by ITenantEntity.</summary>
    public int CompanyId { get; set; }

    /// <summary>FK to the order header (Cascade: deleting the order removes its lines).</summary>
    public int PurchaseOrderId { get; set; }

    /// <summary>
    /// FK to the ordered product (Team 1 table). Unique per order: the same product
    /// cannot appear in two lines of the same order.
    /// </summary>
    public int ProductId { get; set; }

    /// <summary>Quantity ordered from the supplier (DB CHECK: > 0).</summary>
    public int OrderedQty { get; set; }

    /// <summary>
    /// Cumulative quantity received across all partial receipts (DB CHECK: 0 &lt;= ReceivedQty &lt;= OrderedQty).
    /// Updated by the receiving service in the same transaction as the goods receipt.
    /// </summary>
    public int ReceivedQty { get; set; } = 0;

    /// <summary>
    /// Cumulative damaged quantity, always a part of ReceivedQty
    /// (DB CHECK: 0 &lt;= DamagedQty &lt;= ReceivedQty). Feeds the supplier's damage rate in scoring.
    /// </summary>
    public int DamagedQty { get; set; } = 0;

    /// <summary>
    /// Price per unit, copied from SupplierProduct.UnitCost when the order is created (snapshot),
    /// so later price changes never rewrite old orders (DB CHECK: > 0).
    /// </summary>
    public decimal UnitCost { get; set; }

    // Navigation properties

    /// <summary>The owning company (unidirectional navigation).</summary>
    public Company Company { get; set; } = null!;

    /// <summary>The order header this line belongs to.</summary>
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    /// <summary>The ordered product (Team 1 table, one-way dependency).</summary>
    public Product Product { get; set; } = null!;
}