namespace SupplyIQ.API.Entities.Enums;

/// <summary>
/// Defines whether a tenant company account is active or suspended.
/// Stored as readable text ("Active", "Suspended") in SQL Server via Fluent API.
/// </summary>
public enum CompanyStatus
{
    Active,
    Suspended
}
