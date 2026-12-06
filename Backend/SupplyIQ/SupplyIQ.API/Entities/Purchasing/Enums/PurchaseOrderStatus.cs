namespace SupplyIQ.API.Entities.Purchasing.Enums;

/// <summary>
/// Lifecycle states of a PurchaseOrder (Table 15), created after the Manager approves a PurchaseRequest.
/// Stored in SQL Server as readable strings (HasConversion&lt;string&gt;), so the member names below
/// must match the values of the CK_PurchaseOrders_Status_Valid CHECK constraint exactly.
/// Renaming a member requires updating that constraint and adding a migration.
/// </summary>
public enum PurchaseOrderStatus
{
    /// <summary>Order sent to the supplier, nothing received yet. The initial state (also the SQL default).</summary>
    Sent,

    /// <summary>
    /// At least one goods receipt was recorded, but some ordered quantities are still missing.
    /// Further receipts are allowed.
    /// </summary>
    PartiallyReceived,

    /// <summary>
    /// Every item was fully received. ActualDeliveryDate is set at this point,
    /// and further receipts are rejected.
    /// </summary>
    FullyReceived,

    /// <summary>Order cancelled before completion. Further receipts are rejected.</summary>
    Cancelled
}