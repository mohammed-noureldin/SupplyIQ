namespace SupplyIQ.API.Entities.Purchasing.Enums;

/// <summary>
/// Lifecycle states of a PurchaseRequest (Table 13) before it becomes a PurchaseOrder.
/// Stored in SQL Server as readable strings (HasConversion&lt;string&gt;), so the member names below
/// must match the values of the CK_PurchaseRequests_Status_Valid CHECK constraint exactly.
/// Renaming a member requires updating that constraint and adding a migration.
/// </summary>
public enum PurchaseRequestStatus
{
    /// <summary>
    /// Created by the purchasing officer and still editable, not yet sent for approval.
    /// The initial state (also the SQL default).
    /// </summary>
    Draft,

    /// <summary>
    /// Submitted and waiting for the Manager's decision.
    /// Only the Manager may move it to Approved or Rejected.
    /// </summary>
    PendingApproval,

    /// <summary>
    /// Approved by the Manager (DecidedByUserId and DecidedAt are set).
    /// Only an Approved request can produce a PurchaseOrder.
    /// </summary>
    Approved,

    /// <summary>
    /// Rejected by the Manager (DecidedByUserId and DecidedAt are set).
    /// RejectionReason must be filled by the service. A rejected request never produces an order.
    /// </summary>
    Rejected
}