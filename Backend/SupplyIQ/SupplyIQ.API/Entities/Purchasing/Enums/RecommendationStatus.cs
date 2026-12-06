namespace SupplyIQ.API.Entities.Purchasing.Enums;

/// <summary>
/// States of a Recommendation (Table 12), a system-generated reorder suggestion.
/// Stored in SQL Server as readable strings (HasConversion&lt;string&gt;), so the member names below
/// must match the values of the CK_Recommendations_Status_Valid CHECK constraint exactly.
/// Renaming a member requires updating that constraint and adding a migration.
/// </summary>
public enum RecommendationStatus
{
    /// <summary>
    /// Newly calculated and waiting for a decision. The initial state (also the SQL default).
    /// Only ONE Open recommendation per product per company is allowed (filtered unique index).
    /// </summary>
    Open,

    /// <summary>
    /// The Manager approved it, and a PurchaseRequest with status Approved was created from it
    /// in the same transaction. The row stays as history, so a new Open one can be created for the same product.
    /// </summary>
    Approved,

    /// <summary>
    /// The recommendation was dismissed and no request was created from it.
    /// Kept as history, and it frees the product for a new Open recommendation.
    /// </summary>
    Dismissed
}