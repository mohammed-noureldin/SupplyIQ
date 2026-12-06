using SupplyIQ.API.Entities.Purchasing.Enums;

namespace SupplyIQ.API.Entities.Purchasing;

/// <summary>
/// Entity for Table 13: PurchaseRequests.
/// Header of a purchase request created by a PurchasingOfficer that waits for the Manager's decision.
/// Lifecycle: Draft -> PendingApproval -> Approved | Rejected.
/// Can be created manually or generated from a Recommendation.
/// Implements ITenantEntity, so AppDbContext filters it by CompanyId automatically
/// and stamps CompanyId on insert.
/// Mapped by PurchaseRequestConfiguration.
/// </summary>
public class PurchaseRequest : ITenantEntity
{
    /// <summary>Primary key (INT IDENTITY).</summary>
    public int PurchaseRequestId { get; set; }

    /// <summary>
    /// Multi-tenant isolation key (FK to Companies), required by ITenantEntity.
    /// Auto-filtered and auto-stamped by AppDbContext.
    /// </summary>
    public int CompanyId { get; set; }

    /// <summary>
    /// FK to the supplier this request targets.
    /// The FK alone does not check company ownership or IsActive, so the service must validate both.
    /// </summary>
    public int SupplierId { get; set; }

    /// <summary>
    /// Optional FK to the Recommendation this request was generated from.
    /// NULL for manually created requests. Unique when not NULL (filtered unique index):
    /// one Recommendation can create at most one request.
    /// </summary>
    public int? RecommendationId { get; set; }

    /// <summary>
    /// Request lifecycle state, stored as a readable string ("Draft", "PendingApproval", ...).
    /// New requests start as Draft. Only the Manager may move it to Approved or Rejected.
    /// </summary>
    public PurchaseRequestStatus Status { get; set; } = PurchaseRequestStatus.Draft;

    /// <summary>Optional note written by the purchasing officer (NULL allowed, max 300 chars).</summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Reason written by the Manager when rejecting (NULL allowed, max 300 chars).
    /// Stays NULL unless Status is Rejected; the service must require it on rejection.
    /// </summary>
    public string? RejectionReason { get; set; }

    // Audit fields

    /// <summary>FK to the user who created the request (ApplicationUser.Id).</summary>
    public int CreatedByUserId { get; set; }

    /// <summary>
    /// FK to the Manager who approved or rejected the request.
    /// NULL while the request is Draft or PendingApproval.
    /// </summary>
    public int? DecidedByUserId { get; set; }

    /// <summary>
    /// When the request was created (UTC). Defaults to now on the C# side;
    /// the SQL default GETUTCDATE() is only a fallback for direct SQL inserts.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>When the Manager decided (UTC). NULL until the request is approved or rejected.</summary>
    public DateTime? DecidedAt { get; set; }

    // Navigation properties

    /// <summary>The owning company (unidirectional navigation).</summary>
    public Company Company { get; set; } = null!;

    /// <summary>The supplier this request targets.</summary>
    public Supplier Supplier { get; set; } = null!;

    /// <summary>The source Recommendation, or NULL for manual requests.</summary>
    public Recommendation? Recommendation { get; set; }

    /// <summary>The user who created the request.</summary>
    public ApplicationUser CreatedByUser { get; set; } = null!;

    /// <summary>The Manager who decided the request, or NULL while it is still undecided.</summary>
    public ApplicationUser? DecidedByUser { get; set; }

    /// <summary>
    /// Lines of this request (one product + quantity each), so one request can carry several products.
    /// Initialized to an empty list because PurchaseRequestItemConfiguration
    /// uses WithMany(pr => pr.Items) (Cascade on the header).
    /// </summary>
    public ICollection<PurchaseRequestItem> Items { get; set; } = new List<PurchaseRequestItem>();
}