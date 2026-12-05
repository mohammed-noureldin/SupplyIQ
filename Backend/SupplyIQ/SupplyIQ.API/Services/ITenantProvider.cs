namespace SupplyIQ.API.Services;

/// <summary>
/// Request-scoped identity and multi-tenancy provider.
/// Extracts trusted CompanyId and UserId strictly from verified JWT claims.
/// </summary>
public interface ITenantProvider
{
    int? GetCompanyId();
    int? GetUserId();
}
