using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Data.Configurations;

/// <summary>
/// Fluent API SQL Server configuration for Table 5: Categories.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Defines table mapping, column lengths, tenant-scoped unique category names, defaults, and FK delete rules.
/// </summary>
public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the Category entity.</param>
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        // Map this entity explicitly to the "Categories" table in SQL Server
        builder.ToTable("Categories");

        // Define CategoryId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(c => c.CategoryId);

        // Required category name; capped at 100 chars so SQL Server can index it efficiently
        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(100);

        // Optional English name: same length as Name and deliberately NOT required,
        // so the new column is nullable and every existing row stays valid.
        builder.Property(c => c.NameEn)
            .HasMaxLength(100);

        // Optional description; capped at 500 chars and intentionally omits .IsRequired()
        // so SQL Server allows NULL (matching string? in Category.cs)
        builder.Property(c => c.Description)
            .HasMaxLength(500);

        // Optional English description: same length as Description, nullable.
        builder.Property(c => c.DescriptionEn)
            .HasMaxLength(500);

        // Tenant-scoped unique index: blocks duplicate category names inside the same company,
        // while allowing Company 1 and Company 2 to both have a category named "Electronics".
        // Listing CompanyId first also speeds up multi-tenant Global Query Filter lookups.
        builder.HasIndex(c => new { c.CompanyId, c.Name })
            .IsUnique();

        // SQL-level default (BIT DEFAULT 1) so categories start active even on direct SQL inserts
        builder.Property(c => c.IsActive)
            .HasDefaultValue(true);

        // SQL-level UTC timestamp default matching Company and ApplicationUser
        builder.Property(c => c.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // One-to-Many relationship: 1 Company -> Many Categories
        // Empty .WithMany() tells EF Core that Company does not keep a Categories collection property.
        // DeleteBehavior.Restrict prevents wiping categories on company delete and avoids multiple cascade paths.
        builder.HasOne(c => c.Company)
            .WithMany()
            .HasForeignKey(c => c.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
