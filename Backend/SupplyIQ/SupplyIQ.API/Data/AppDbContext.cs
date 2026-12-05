using System.Reflection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Data;

/// <summary>
/// Central Entity Framework Core database context for SupplyIQ (Team 1: Core &amp; Inventory).
/// Inherits IdentityDbContext&lt;ApplicationUser, IdentityRole&lt;int&gt;, int&gt; to provide
/// Users, Roles, and UserRoles tables using int primary keys.
/// Automatically applies all Fluent API configurations in Data/Configurations/ and enforces
/// multi-tenant isolation on every ITenantEntity via Global Query Filters and SaveChangesAsync.
/// </summary>
public class AppDbContext : IdentityDbContext<ApplicationUser, IdentityRole<int>, int>
{
    /// <summary>
    /// Tenant CompanyId for the current scoped HTTP request (null during anonymous endpoints or migrations).
    /// Stored as an instance field so SaveChangesAsync can tell whether a request has an authenticated tenant.
    /// </summary>
    private readonly int? _currentCompanyId;

    /// <summary>
    /// Concrete tenant ID used by Global Query Filters (0 when unauthenticated, returning 0 rows fail-closed).
    /// Stored as an instance field so EF Core parameterizes Global Query Filters dynamically per request.
    /// </summary>
    private readonly int _tenantFilterId;

    /// <summary>
    /// Initializes a new scoped AppDbContext per HTTP request.
    /// </summary>
    /// <param name="options">SQL Server connection and EF Core options configured in Program.cs.</param>
    /// <param name="tenantProvider">
    /// Optional provider that extracts CompanyId from the active JWT token.
    /// Defaults to null so design-time tools or unit tests can still construct AppDbContext safely.
    /// </param>
    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ITenantProvider? tenantProvider = null)
        : base(options)
    {
        _currentCompanyId = tenantProvider?.GetCompanyId();
        _tenantFilterId = _currentCompanyId ?? 0;
    }

    // NOTE: Users (Table 2), Roles (Table 3), and UserRoles (Table 4) DbSets
    // are already inherited automatically from IdentityDbContext.

    /// <summary>Table 1: Tenant organizations using SupplyIQ.</summary>
    public DbSet<Company> Companies => Set<Company>();

    /// <summary>Table 5: Product categories scoped per company.</summary>
    public DbSet<Category> Categories => Set<Category>();

    /// <summary>Table 6: Master product catalog scoped per company.</summary>
    public DbSet<Product> Products => Set<Product>();

    /// <summary>Table 7: Physical storage warehouses scoped per company.</summary>
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();

    /// <summary>Table 8: Live inventory snapshot per (Company, Product, Warehouse) with RowVersion.</summary>
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();

    /// <summary>Table 9: Immutable append-only IN/OUT/TRANSFER audit ledger.</summary>
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    /// <summary>
    /// Builds the EF Core database model once at startup or migration time.
    /// Execution order is critical: (1) Identity base schema, (2) Fluent API files, (3) Multi-tenant filters.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Step 1: MUST run first so ASP.NET Core Identity configures keys and tables
        // for AspNetUsers, AspNetRoles, AspNetUserRoles, Claims, Logins, and Tokens.
        base.OnModelCreating(modelBuilder);

        // Step 2: Automatically discovers and runs all 7 IEntityTypeConfiguration<T> classes
        // inside SupplyIQ.API (Data/Configurations/*.cs), layering custom rules on top of Identity.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Step 3: Automatically applies the multi-tenant Global Query Filter to every entity
        // that implements ITenantEntity (ApplicationUser, Category, Product, Warehouse,
        // StockBalance, StockMovement — and any future Team 2 entities automatically).
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantEntity).IsAssignableFrom(entityType.ClrType))
            {
                var method = typeof(AppDbContext)
                    .GetMethod(nameof(ApplyTenantQueryFilter), BindingFlags.NonPublic | BindingFlags.Instance)!
                    .MakeGenericMethod(entityType.ClrType);

                method.Invoke(this, new object[] { modelBuilder });
            }
        }
    }

    /// <summary>
    /// Generic helper invoked via reflection in OnModelCreating to attach a strongly-typed
    /// Global Query Filter to a single ITenantEntity type.
    /// Fail-closed behavior: when _currentCompanyId is null (unauthenticated or background scope),
    /// _tenantFilterId is 0 so queries return 0 rows instead of leaking all tenants' rows.
    /// Any anonymous or background code that needs to read an ITenantEntity must call .IgnoreQueryFilters().
    /// Do NOT call UserManager.FindByEmailAsync or FindByIdAsync in anonymous endpoints, because Identity's
    /// stores do not apply .IgnoreQueryFilters() and those lookups will always return null.
    /// </summary>
    private void ApplyTenantQueryFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ITenantEntity
    {
        modelBuilder.Entity<TEntity>()
            .HasQueryFilter(e => e.CompanyId == _tenantFilterId);
    }

    /// <summary>
    /// Intercepts synchronous saves to enforce strict multi-tenant CompanyId isolation
    /// before writing changes to SQL Server.
    /// </summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceTenantIsolation();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <summary>
    /// Intercepts asynchronous saves to enforce strict multi-tenant CompanyId isolation
    /// before writing changes to SQL Server.
    /// </summary>
    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnforceTenantIsolation();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Validates and stamps ITenantEntity rows on insert and blocks cross-tenant CompanyId reassignment on update.
    /// </summary>
    private void EnforceTenantIsolation()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantEntity>())
        {
            if (entry.State == EntityState.Added && _currentCompanyId.HasValue)
            {
                if (entry.Entity.CompanyId != 0 && entry.Entity.CompanyId != _currentCompanyId.Value)
                {
                    throw new UnauthorizedAccessException("Cannot insert an entity belonging to a different company.");
                }

                entry.Entity.CompanyId = _currentCompanyId.Value;
            }
            else if (entry.State == EntityState.Modified)
            {
                var originalCompanyId = entry.Property(nameof(ITenantEntity.CompanyId)).OriginalValue;
                if (originalCompanyId is int orig && entry.Entity.CompanyId != orig)
                {
                    throw new UnauthorizedAccessException("Cannot change CompanyId on an existing entity.");
                }
            }
        }
    }
}
