namespace SupplyIQ.API.Entities.Purchasing;

/// <summary>
/// Entity for Table 14: PurchaseRequestItems.
/// One line of a purchase request: one product and the quantity requested,
/// which lets a single request carry more than one product.
/// When the Manager approves the request, these lines are copied into PurchaseOrderItems.
/// Implements ITenantEntity, so AppDbContext filters it by CompanyId automatically
/// and stamps CompanyId on insert.
/// Mapped by PurchaseRequestItemConfiguration.
/// </summary>
public class PurchaseRequestItem : ITenantEntity
{
    /// <summary>Primary key (INT IDENTITY).</summary>
    public int PurchaseRequestItemId { get; set; }

    /// <summary>
    /// Multi-tenant isolation key (FK to Companies), required by ITenantEntity.
    /// Auto-filtered and auto-stamped by AppDbContext.
    /// </summary>
    public int CompanyId { get; set; }

    /// <summary>FK to the request header (Cascade: deleting the request removes its lines).</summary>
    public int PurchaseRequestId { get; set; }

    /// <summary>
    /// FK to the requested product (Team 1 table, one-way dependency).
    /// Unique per request: the same product cannot appear in two lines of the same request.
    /// The FK alone does not check company ownership, so the service must validate it.
    /// </summary>
    public int ProductId { get; set; }

    /// <summary>Quantity requested (DB CHECK: > 0).</summary>
    public int Quantity { get; set; }

    // Navigation properties

    /// <summary>The owning company (unidirectional navigation).</summary>
    public Company Company { get; set; } = null!;

    /// <summary>The request header this line belongs to.</summary>
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    /// <summary>The requested product (Team 1 table, one-way dependency).</summary>
    public Product Product { get; set; } = null!;
}