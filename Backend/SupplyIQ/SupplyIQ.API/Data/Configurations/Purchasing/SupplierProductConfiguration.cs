using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities.Purchasing;

namespace SupplyIQ.API.Data.Configurations.Purchasing;

/// <summary>
/// Fluent API SQL Server configuration for Table 11: SupplierProducts.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Represents what a supplier sells: the price (UnitCost) and delivery time (LeadTimeDays) for one product.
/// It is the source of the "best supplier" choice in Recommendations and of the UnitCost snapshot in
/// PurchaseOrderItems. Configures CHECK constraints, decimal precision, a unique (supplier, product) index,
/// a lookup index by product, and 3 Restrict foreign keys (Company, Supplier, Product).
/// </summary>
public class SupplierProductConfiguration : IEntityTypeConfiguration<SupplierProduct>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the SupplierProduct entity.</param>
    public void Configure(EntityTypeBuilder<SupplierProduct> builder)
    {
        // Map explicitly to "SupplierProducts" and attach database-level CHECK constraints:
        // 1. UnitCost must be strictly positive (a supplier price of zero or less makes no sense).
        // 2. LeadTimeDays can be 0 (same-day delivery) but never negative.
        builder.ToTable("SupplierProducts", t =>
        {
            t.HasCheckConstraint(
                "CK_SupplierProducts_UnitCost_Positive",
                "[UnitCost] > 0");

            t.HasCheckConstraint(
                "CK_SupplierProducts_LeadTimeDays_NonNegative",
                "[LeadTimeDays] >= 0");
        });

        // Define SupplierProductId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(sp => sp.SupplierProductId);

        // Money column: DECIMAL(18,2). The current price this supplier charges for the product.
        // Orders copy it into PurchaseOrderItems.UnitCost as a snapshot, so changing it later
        // never rewrites the history of existing orders.
        builder.Property(sp => sp.UnitCost)
            .HasColumnType("decimal(18,2)");

        // Unique composite index (non-FK): a supplier can have only ONE price row per product.
        // To change the price, update the existing row instead of adding a new one.
        builder.HasIndex(sp => new { sp.SupplierId, sp.ProductId })
            .IsUnique();

        // Performance index (non-unique): speeds up "which suppliers sell this product?" lookups
        // used by the best-supplier calculation in Recommendations. The unique index above starts
        // with SupplierId, so it cannot serve searches by ProductId.
        builder.HasIndex(sp => new { sp.CompanyId, sp.ProductId });

        // FK #1: 1 Company -> Many SupplierProducts (unidirectional, Restrict)
        // CompanyId also feeds the Global Query Filter (ITenantEntity) that isolates each company's data.
        builder.HasOne(sp => sp.Company)
            .WithMany()
            .HasForeignKey(sp => sp.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #2: 1 Supplier -> Many SupplierProducts (unidirectional, Restrict)
        // Suppliers are soft-deleted with IsActive = false, so their price rows are never orphaned.
        builder.HasOne(sp => sp.Supplier)
            .WithMany()
            .HasForeignKey(sp => sp.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #3: 1 Product -> Many SupplierProducts (unidirectional, Restrict)
        // Points to Team 1's Products table (one-way dependency, never the opposite).
        // Blocks hard-deleting a product that a supplier sells.
        builder.HasOne(sp => sp.Product)
            .WithMany()
            .HasForeignKey(sp => sp.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}