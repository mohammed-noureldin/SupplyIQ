using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities.Purchasing;

namespace SupplyIQ.API.Data.Configurations.Purchasing;

/// <summary>
/// Fluent API SQL Server configuration for Table 14: PurchaseRequestItems.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Represents one line of a purchase request (one product and its requested quantity), which lets a single
/// request carry more than one product. Configures a positive-quantity CHECK constraint,
/// a unique (request, product) index, and 3 foreign keys:
/// 2 Restrict (Company, Product) and 1 Cascade (PurchaseRequest header).
/// </summary>
public class PurchaseRequestItemConfiguration : IEntityTypeConfiguration<PurchaseRequestItem>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the PurchaseRequestItem entity.</param>
    public void Configure(EntityTypeBuilder<PurchaseRequestItem> builder)
    {
        // Map explicitly to "PurchaseRequestItems" and attach a database-level CHECK constraint:
        // Quantity must always be strictly positive (a line must request something).
        builder.ToTable("PurchaseRequestItems", t =>
        {
            t.HasCheckConstraint(
                "CK_PurchaseRequestItems_Quantity_Positive",
                "[Quantity] > 0");
        });

        // Define PurchaseRequestItemId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(pri => pri.PurchaseRequestItemId);

        // Unique composite index (non-FK): the same product cannot appear twice in the same PurchaseRequest.
        // To request more of a product, increase the Quantity of the existing line instead.
        builder.HasIndex(pri => new { pri.PurchaseRequestId, pri.ProductId })
            .IsUnique();

        // FK #1: 1 Company -> Many PurchaseRequestItems (unidirectional, Restrict)
        // CompanyId also feeds the Global Query Filter (ITenantEntity) that isolates each company's data.
        builder.HasOne(pri => pri.Company)
            .WithMany()
            .HasForeignKey(pri => pri.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #2: 1 PurchaseRequest (header) -> Many PurchaseRequestItems (bidirectional via pr.Items, Cascade)
        // The only Cascade in this table: a line cannot exist without its request, so deleting
        // a request removes its lines. Safe because no other cascade path reaches this table.
        builder.HasOne(pri => pri.PurchaseRequest)
            .WithMany(pr => pr.Items)
            .HasForeignKey(pri => pri.PurchaseRequestId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK #3: 1 Product -> Many PurchaseRequestItems (unidirectional, Restrict)
        // Points to Team 1's Products table (one-way dependency, never the opposite).
        // Blocks hard-deleting a product that appears in any request.
        builder.HasOne(pri => pri.Product)
            .WithMany()
            .HasForeignKey(pri => pri.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}