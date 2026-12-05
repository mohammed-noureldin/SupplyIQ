namespace SupplyIQ.API.Services;

/// <summary>
/// Provides the current tenant's CompanyId for the active request.
/// Keeps AppDbContext decoupled from HTTP and JWT details so multi-tenant
/// Global Query Filters work cleanly in Web API requests, migrations, and tests.
/// </summary>
public interface ITenantProvider
{
    /// <summary>
    /// Returns the authenticated user's CompanyId from their JWT token.
    /// Returns null when there is no authenticated tenant context
    /// (such as during Login, Register, database seeding, or EF Core migrations).
    /// </summary>
    int? GetCompanyId();
}

