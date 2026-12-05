namespace SupplyIQ.API.Entities;


/// <summary>
/// Multi-tenancy contract (tag) for any database table owned by a single company.
/// Any entity implementing this interface automatically gets filtered by CompanyId
/// in AppDbContext so one company can never read another company's data.
/// Not used on: Company (is the tenant), Roles (global), or UserRoles (linked via Users).
/// </summary>
public interface ITenantEntity
{
    int CompanyId { get; set; }
}
