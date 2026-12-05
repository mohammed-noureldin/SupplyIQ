using Microsoft.AspNetCore.Identity;

namespace SupplyIQ.API.Entities;

/// <summary>
/// Represents an employee account belonging to a company (Table 2: Users / AspNetUsers).
/// Inherits from IdentityUser<int> so already has  Id, UserName, Email, PasswordHash, etc. for ASP.NET Identity
/// also already wrote role.cs which has Id, Name, NormalizedName, ConcurrencyStamp and userrole.cs for the many-to-many relationship between users and roles.
/// Implements ITenantEntity so every user is tied to one CompanyId and protected by multi-tenant filtering.
/// </summary>
public class ApplicationUser : IdentityUser<int>, ITenantEntity
{
    /// <summary>
    /// Foreign Key pointing to the owning Company (required by ITenantEntity).
    /// </summary>
    public int CompanyId { get; set; }

    /// <summary>
    /// Display name shown in the UI and audit logs (e.g., "Ahmed Mohamed").
    /// </summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// Soft-disable flag. Set to false when an employee leaves so they cannot log in,
    /// while preserving their historical StockMovements audit trail.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// UTC timestamp of when the user account was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Reference navigation property (not a SQL column): links back to the parent Company.
    /// Completes the One-to-Many relationship with Company.Users.
    /// </summary>
    public Company Company { get; set; } = null!;
}
