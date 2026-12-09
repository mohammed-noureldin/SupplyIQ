namespace SupplyIQ.API.Entities.Purchasing;

/// <summary>
/// Entity for Table 10: Suppliers.
/// A supplier that a company buys from. Referenced by SupplierProducts (what it sells and at what price),
/// PurchaseRequests, PurchaseOrders and Recommendations.
/// Never hard-deleted: it is deactivated with IsActive = false so existing history stays valid.
/// Implements ITenantEntity, so AppDbContext filters it by CompanyId automatically
/// and stamps CompanyId on insert.
/// Mapped by SupplierConfiguration.
/// </summary>
public class Supplier : ITenantEntity
{
    /// <summary>Primary key (INT IDENTITY).</summary>
    public int SupplierId { get; set; }

    /// <summary>
    /// Multi-tenant isolation key (FK to Companies), required by ITenantEntity.
    /// Auto-filtered and auto-stamped by AppDbContext.
    /// </summary>
    public int CompanyId { get; set; }

    /// <summary>
    /// Supplier name (NOT NULL, max 150 chars).
    /// Unique per company (unique index on CompanyId + Name): two companies may use the same name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional English supplier name (bilingual demo data).
    /// Returned instead of Name when the request asks for English ("X-Language: en").
    /// Null or empty falls back to Name.
    /// </summary>
    public string? NameEn { get; set; }

    /// <summary>Optional contact phone number (NULL allowed, max 30 chars).</summary>
    public string? Phone { get; set; }

    /// <summary>Optional contact email (NULL allowed, max 150 chars).</summary>
    public string? Email { get; set; }

    /// <summary>
    /// Soft-delete flag. True for a new supplier (SQL default 1).
    /// Set to false instead of deleting. The FK does not block linking an inactive supplier,
    /// so services creating requests or recommendations must check IsActive themselves.
    /// </summary>
    public bool IsActive { get; set; } = true;

    // Navigation properties

    /// <summary>The owning company (unidirectional navigation).</summary>
    public Company Company { get; set; } = null!;
}