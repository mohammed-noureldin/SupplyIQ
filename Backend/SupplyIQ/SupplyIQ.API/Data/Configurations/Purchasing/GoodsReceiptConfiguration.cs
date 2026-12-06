using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities.Purchasing;

namespace SupplyIQ.API.Data.Configurations.Purchasing;

/// <summary>
/// Fluent API SQL Server configuration for Table 17: GoodsReceipts.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Represents the header of one delivery (one row per receiving operation), which allows partial receipts
/// against a single PurchaseOrder. Configures column types, a UTC timestamp default,
/// and 3 Restrict foreign keys (Company, PurchaseOrder, ReceivedByUser).
/// </summary>
public class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the GoodsReceipt entity.</param>
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        // Map explicitly to the "GoodsReceipts" table instead of relying on EF Core's naming convention.
        builder.ToTable("GoodsReceipts");

        // Define GoodsReceiptId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(gr => gr.GoodsReceiptId);

        // Store the receipt time as datetime2 (UTC), and let SQL Server stamp it automatically
        // at insert time if the application doesn't provide a value.
        builder.Property(gr => gr.ReceivedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        // Optional free-text note about the delivery (e.g. "box damaged on arrival");
        // omits .IsRequired() so the column allows NULL, capped at NVARCHAR(300).
        builder.Property(gr => gr.Notes)
            .HasMaxLength(300);

        // FK #1: 1 Company -> Many GoodsReceipts (unidirectional, Restrict)
        // CompanyId also feeds the Global Query Filter (ITenantEntity) that isolates each company's data.
        builder.HasOne(gr => gr.Company)
            .WithMany()
            .HasForeignKey(gr => gr.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #2: 1 PurchaseOrder -> Many GoodsReceipts (unidirectional, Restrict)
        // "Many" because one order can be delivered in several partial shipments.
        // Blocks hard-deleting an order that already has receipts.
        builder.HasOne(gr => gr.PurchaseOrder)
            .WithMany()
            .HasForeignKey(gr => gr.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #3: Warehouse keeper who received the goods -> points to ApplicationUser.Id (IdentityUser<int>).
        // Explicit HasForeignKey is required because the column name is ReceivedByUserId, not ApplicationUserId.
        // Restrict preserves the audit trail when employees leave (use IsActive = false instead).
        builder.HasOne(gr => gr.ReceivedByUser)
            .WithMany()
            .HasForeignKey(gr => gr.ReceivedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}