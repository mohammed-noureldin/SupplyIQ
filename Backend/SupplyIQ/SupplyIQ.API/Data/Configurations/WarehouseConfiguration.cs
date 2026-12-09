using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Data.Configurations;

/// <summary>
/// Fluent API SQL Server configuration for Table 7: Warehouses.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Defines table mapping, column lengths, tenant-scoped unique warehouse names, defaults, and FK delete rules.
/// </summary>
public class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the Warehouse entity.</param>
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        // Map this entity explicitly to the "Warehouses" table in SQL Server
        builder.ToTable("Warehouses");

        // Define WarehouseId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(w => w.WarehouseId);

        // Required warehouse name (e.g., "Cairo Main Warehouse"); capped at 100 chars per contract
        builder.Property(w => w.Name)
            .IsRequired()
            .HasMaxLength(100);

        // Optional English name: same length as Name and deliberately NOT required,
        // so the new column is nullable and every existing row stays valid.
        builder.Property(w => w.NameEn)
            .HasMaxLength(100);

        // Optional physical address or branch note; capped at 150 chars and omits .IsRequired() so SQL Server allows NULL
        // (matching string? in Warehouse.cs)
        builder.Property(w => w.Location)
            .HasMaxLength(150);

        // Optional English location: same length as Location, nullable.
        builder.Property(w => w.LocationEn)
            .HasMaxLength(150);

        // Tenant-scoped unique index: blocks duplicate warehouse names inside the same company,
        // while allowing Company 1 and Company 2 to both have a warehouse named "Main Warehouse".
        // Listing CompanyId first also accelerates multi-tenant Global Query Filter queries.
        builder.HasIndex(w => new { w.CompanyId, w.Name })
            .IsUnique();

        // SQL-level default (BIT DEFAULT 1) so new warehouses start active even on direct SQL inserts
        builder.Property(w => w.IsActive)
            .HasDefaultValue(true);

        // SQL-level UTC timestamp default matching Company, ApplicationUser, Category, and Product
        builder.Property(w => w.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // One-to-Many relationship: 1 Company -> Many Warehouses
        // Empty .WithMany() tells EF Core that Company does not keep a Warehouses collection property.
        // DeleteBehavior.Restrict prevents accidental data wipes and avoids SQL Server multiple cascade paths.
        builder.HasOne(w => w.Company)
            .WithMany()
            .HasForeignKey(w => w.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
