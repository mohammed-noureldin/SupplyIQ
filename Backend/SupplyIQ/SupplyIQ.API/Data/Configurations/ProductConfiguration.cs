using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Data.Configurations;

/// <summary>
/// Fluent API SQL Server configuration for Table 6: Products.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Defines table mapping, SQL CHECK constraints, decimal(18,2) pricing precision,
/// tenant-scoped SKU uniqueness, filtered barcode uniqueness, and Restrict FK rules.
/// </summary>
public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the Product entity.</param>
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        // Map explicitly to "Products" and attach database-level CHECK constraints.
        // Modern EF Core defines CHECK constraints inside ToTable() so SQL Server blocks
        // negative prices or negative min stock levels even on direct SQL inserts/updates.
        builder.ToTable("Products", t =>
        {
            t.HasCheckConstraint("CK_Products_Price_NonNegative", "[Price] >= 0");
            t.HasCheckConstraint("CK_Products_MinStockLevel_NonNegative", "[MinStockLevel] >= 0");
        });

        // Define ProductId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(p => p.ProductId);

        // Required internal SKU (e.g., "LAP-001"); capped at 50 chars for compact indexing
        builder.Property(p => p.Code)
            .IsRequired()
            .HasMaxLength(50);

        // Optional manufacturer barcode (EAN/UPC); omits .IsRequired() so SQL Server allows NULL
        builder.Property(p => p.Barcode)
            .HasMaxLength(50);

        // Required product display name
        builder.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(150);

        // Optional English name: same length as Name, nullable (no .IsRequired()),
        // so the migration only adds an empty column and no existing row changes.
        builder.Property(p => p.NameEn)
            .HasMaxLength(150);

        // Optional detailed product notes; omits .IsRequired() so SQL Server allows NULL
        builder.Property(p => p.Description)
            .HasMaxLength(1000);

        // Required measurement unit (e.g., "Piece", "Box", "Kg") with SQL-level fallback default
        builder.Property(p => p.Unit)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("Piece");

        // Optional English unit ("Piece", "Box", "Roll"...): same length as Unit, nullable.
        builder.Property(p => p.UnitEn)
            .HasMaxLength(20);

        // Exact SQL DECIMAL(18,2) currency storage (up to 16 digits before decimal + 2 decimal places).
        // Prevents EF Core's silent decimal truncation warning during Add-Migration.
        builder.Property(p => p.Price)
            .HasPrecision(18, 2);

        // SQL-level default of 0 so products without an explicit threshold default to 0
        builder.Property(p => p.MinStockLevel)
            .HasDefaultValue(0);

        // SQL-level default (BIT DEFAULT 1) matching Company, ApplicationUser, and Category
        builder.Property(p => p.IsActive)
            .HasDefaultValue(true);

        // SQL-level UTC timestamp default
        builder.Property(p => p.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Tenant-scoped SKU uniqueness: one company cannot reuse the same Code twice,
        // while two different companies can both have a product coded "ITEM-01".
        builder.HasIndex(p => new { p.CompanyId, p.Code })
            .IsUnique();

        // Filtered tenant-scoped barcode uniqueness:
        // Without HasFilter, SQL Server treats two NULL barcodes as duplicates and crashes.
        // With "[Barcode] IS NOT NULL", unlimited products can leave Barcode empty (NULL),
        // while any two products in the same company with an actual barcode must be distinct.
        builder.HasIndex(p => new { p.CompanyId, p.Barcode })
            .IsUnique()
            .HasFilter("[Barcode] IS NOT NULL");

        // One-to-Many relationship: 1 Company -> Many Products (unidirectional; Company has no Products list)
        // DeleteBehavior.Restrict prevents multiple cascade paths in SQL Server.
        builder.HasOne(p => p.Company)
            .WithMany()
            .HasForeignKey(p => p.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // One-to-Many relationship: 1 Category -> Many Products (bidirectional via Category.Products)
        // DeleteBehavior.Restrict blocks deleting a category that still has products assigned to it.
        builder.HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
