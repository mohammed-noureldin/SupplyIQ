using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities.Purchasing;

namespace SupplyIQ.API.Data.Configurations.Purchasing;

/// <summary>
/// Fluent API SQL Server configuration for Table 10: Suppliers.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Represents a supplier that a company buys from. Configures column lengths, a SQL-level default for
/// the IsActive soft-delete flag, a unique (company, name) index, and 1 Restrict foreign key (Company).
/// </summary>
public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the Supplier entity.</param>
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        // Map explicitly to the "Suppliers" table instead of relying on EF Core's naming convention.
        builder.ToTable("Suppliers");

        // Define SupplierId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(s => s.SupplierId);

        // Supplier name: IsRequired() maps to NOT NULL, capped at NVARCHAR(150).
        builder.Property(s => s.Name)
            .IsRequired()
            .HasMaxLength(150);

        // Optional English name: same length as Name, nullable (no .IsRequired()),
        // so the migration only adds an empty column and no existing row changes.
        builder.Property(s => s.NameEn)
            .HasMaxLength(150);

        // Optional contact phone number; omits .IsRequired() so the column allows NULL, capped at NVARCHAR(30).
        builder.Property(s => s.Phone)
            .HasMaxLength(30);

        // Optional contact email; omits .IsRequired() so the column allows NULL, capped at NVARCHAR(150).
        builder.Property(s => s.Email)
            .HasMaxLength(150);

        // Soft-delete flag: SQL-level default of 1 (true) so every new supplier starts active.
        // Suppliers are never hard-deleted (they are referenced by requests, orders and recommendations);
        // deactivate them with IsActive = false instead.
        builder.Property(s => s.IsActive)
            .HasDefaultValue(true);

        // Unique composite index (non-FK): a company cannot have two suppliers with the same name,
        // but two different companies can. Also speeds up supplier lookups by name inside a company.
        builder.HasIndex(s => new { s.CompanyId, s.Name })
            .IsUnique();

        // FK #1: 1 Company -> Many Suppliers (unidirectional, Restrict)
        // CompanyId also feeds the Global Query Filter (ITenantEntity) that isolates each company's data.
        builder.HasOne(s => s.Company)
            .WithMany()
            .HasForeignKey(s => s.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}