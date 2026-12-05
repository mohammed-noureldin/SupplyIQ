using System.Security.Claims;

namespace SupplyIQ.API.Services;

/// <summary>
/// Reads the current authenticated tenant's CompanyId from the active HTTP request's JWT claims.
/// Registered as Scoped in Program.cs and injected into AppDbContext to power multi-tenant
/// Global Query Filters and SaveChangesAsync auto-stamping.
/// </summary>
public class TenantProvider : ITenantProvider
{
    /// <summary>
    /// Provides thread-safe access to the current HTTP request (and its authenticated User claims)
    /// from outside controllers. Returns null when running outside an HTTP request (e.g., migrations).
    /// </summary>
    private readonly IHttpContextAccessor _httpContextAccessor;

    /// <summary>
    /// Initializes TenantProvider with ASP.NET Core's built-in IHttpContextAccessor.
    /// </summary>
    /// <param name="httpContextAccessor">Registered via builder.Services.AddHttpContextAccessor() in Program.cs.</param>
    public TenantProvider(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// Extracts and parses the "CompanyId" claim from the current user's JWT token.
    /// Returns null if there is no active HTTP context, no authenticated user,
    /// or the claim is missing/not a valid integer.
    /// </summary>
    public int? GetCompanyId()
    {
        // Safely navigate HttpContext -> User -> "CompanyId" claim using null-conditional (?.) operators
        // so migrations, seeding, Login, and Register never throw a NullReferenceException.
        var companyIdClaim = _httpContextAccessor.HttpContext?
            .User?
            .FindFirst("CompanyId")?
            .Value;

        // Parse strictly into an int; returns null if missing or malformed instead of throwing FormatException.
        return int.TryParse(companyIdClaim, out var companyId)
            ? companyId
            : null;
    }
}
