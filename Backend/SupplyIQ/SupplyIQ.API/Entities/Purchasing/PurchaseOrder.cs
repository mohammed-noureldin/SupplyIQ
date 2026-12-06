using SupplyIQ.API.Entities.Purchasing.Enums;

namespace SupplyIQ.API.Entities.Purchasing;

/// <summary>
/// Entity for Table 15: PurchaseOrders.
/// Header of an order sent to a supplier after the Manager approves a PurchaseRequest (1:1 with the request).
/// Tracks its own lifecycle through Status (Sent -> PartiallyReceived -> FullyReceived, or Cancelled).
/// Implements ITenantEntity, so AppDbContext filters it by CompanyId automatically.
/// Mapped by PurchaseOrderConfiguration.
/// </summary>
public class PurchaseOrder : ITenantEntity
{
    /// <summary>Primary key (INT IDENTITY).</summary>
    public int PurchaseOrderId { get; set; }

    /// <summary>Multi-tenant isolation key (FK to Companies), required by ITenantEntity.</summary>
    public int CompanyId { get; set; }

    /// <summary>FK to the approved PurchaseRequest (unique: one order per request).</summary>
    public int PurchaseRequestId { get; set; }

    /// <summary>FK to the supplier the order is sent to.</summary>
    public int SupplierId { get; set; }

    /// <summary>FK to the destination warehouse where received goods will be stocked (IN movement).</summary>
    public int WarehouseId { get; set; }

    /// <summary>When the order was created (UTC). Defaults to now on the C# side.</summary>
    public DateTime OrderDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Promised delivery date (date only, SQL 'date').
    /// Calculated by the service as OrderDate + the longest LeadTimeDays among the order's items.
    /// </summary>
    public DateOnly ExpectedDeliveryDate { get; set; }

    /// <summary>
    /// Real completion date (date only). NULL until the order becomes FullyReceived.
    /// Compared with ExpectedDeliveryDate to measure the supplier's on-time delivery.
    /// </summary>
    public DateOnly? ActualDeliveryDate { get; set; }

    /// <summary>
    /// Order lifecycle state, stored as a readable string ("Sent", "PartiallyReceived", ...).
    /// New orders start as Sent. Receiving is rejected when the order is FullyReceived or Cancelled.
    /// </summary>
    public PurchaseOrderStatus Status { get; set; } = PurchaseOrderStatus.Sent;

    /// <summary>FK to the user who created the order (audit).</summary>
    public int CreatedByUserId { get; set; }

    /// <summary>
    /// Optimistic concurrency token (SQL Server rowversion), updated automatically on every change.
    /// A conflicting concurrent update throws DbUpdateConcurrencyException (retry with a fresh context).
    /// </summary>
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    // Navigation properties

    /// <summary>The owning company (unidirectional navigation).</summary>
    public Company Company { get; set; } = null!;

    /// <summary>The approved request this order came from (one-to-one).</summary>
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    /// <summary>The supplier the order is sent to.</summary>
    public Supplier Supplier { get; set; } = null!;

    /// <summary>The destination warehouse (Team 1 table, one-way dependency).</summary>
    public Warehouse Warehouse { get; set; } = null!;

    /// <summary>The user who created the order.</summary>
    public ApplicationUser CreatedByUser { get; set; } = null!;

    /// <summary>
    /// Lines of this order. Initialized to an empty list because
    /// PurchaseOrderItemConfiguration uses WithMany(po => po.Items) (Cascade on the header).
    /// </summary>
    public ICollection<PurchaseOrderItem> Items { get; set; } = new List<PurchaseOrderItem>();
}