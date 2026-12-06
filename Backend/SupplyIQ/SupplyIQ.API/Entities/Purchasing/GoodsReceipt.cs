namespace SupplyIQ.API.Entities.Purchasing;

/// <summary>
/// Entity for Table 17: GoodsReceipts.
/// Header of one delivery (one row per receiving event) against a PurchaseOrder.
/// One order can have many receipts, which is what allows partial deliveries.
/// Implements ITenantEntity, so AppDbContext filters it by CompanyId automatically
/// and stamps CompanyId on insert.
/// Mapped by GoodsReceiptConfiguration.
/// </summary>
public class GoodsReceipt : ITenantEntity
{
    /// <summary>Primary key (INT IDENTITY).</summary>
    public int GoodsReceiptId { get; set; }

    /// <summary>
    /// Multi-tenant isolation key (FK to Companies), required by ITenantEntity.
    /// Auto-filtered and auto-stamped by AppDbContext.
    /// </summary>
    public int CompanyId { get; set; }

    /// <summary>FK to the PurchaseOrder being received (one order -> many receipts).</summary>
    public int PurchaseOrderId { get; set; }

    /// <summary>
    /// FK to the user who received the shipment (ApplicationUser.Id).
    /// Which roles may receive (WarehouseKeeper only, or Manager too) is an open permission decision.
    /// </summary>
    public int ReceivedByUserId { get; set; }

    /// <summary>
    /// When the goods were received (UTC). Defaults to now on the C# side;
    /// the SQL default GETUTCDATE() is only a fallback for direct SQL inserts.
    /// </summary>
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Optional free-text note about the delivery (NULL allowed, max 300 chars).</summary>
    public string? Notes { get; set; }

    // Navigation properties

    /// <summary>The owning company (unidirectional navigation).</summary>
    public Company Company { get; set; } = null!;

    /// <summary>The order this delivery belongs to.</summary>
    public PurchaseOrder PurchaseOrder { get; set; } = null!;

    /// <summary>The user who received the goods.</summary>
    public ApplicationUser ReceivedByUser { get; set; } = null!;

    /// <summary>
    /// Lines received in this delivery. Initialized to an empty list because
    /// GoodsReceiptItemConfiguration uses WithMany(gr => gr.Items) (Cascade on the header).
    /// </summary>
    public ICollection<GoodsReceiptItem> Items { get; set; } = new List<GoodsReceiptItem>();
}