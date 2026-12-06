using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities.Purchasing;
using SupplyIQ.API.Entities.Purchasing.Enums;

namespace SupplyIQ.API.Data.Configurations.Purchasing;

/// <summary>
/// Fluent API SQL Server configuration for Table 15: PurchaseOrders.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Represents a purchase order sent to a supplier after the Manager approves a PurchaseRequest.
/// Configures readable string enum storage with a strict SQL CHECK constraint, date column types,
/// a RowVersion concurrency token, 3 performance/uniqueness indexes, and 5 Restrict foreign keys.
/// </summary>
public class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the PurchaseOrder entity.</param>
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        // Map explicitly to "PurchaseOrders" and attach a database-level CHECK constraint so
        // Status must be one of the 4 valid string labels even on direct SQL inserts.
        builder.ToTable("PurchaseOrders", t =>
        {
            t.HasCheckConstraint(
                "CK_PurchaseOrders_Status_Valid",
                "[Status] IN ('Sent', 'PartiallyReceived', 'FullyReceived', 'Cancelled')");
        });

        // Define PurchaseOrderId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(po => po.PurchaseOrderId);

        // Order creation timestamp (UTC). SQL Server stamps it automatically if the app doesn't provide a value.
        builder.Property(po => po.OrderDate)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        // Date-only column (no time part): the delivery date promised to us.
        // Calculated by the service as OrderDate + the longest LeadTimeDays among the order's items.
        builder.Property(po => po.ExpectedDeliveryDate)
            .HasColumnType("date");

        // Date-only column, NULL until the order becomes FullyReceived.
        // Supplier scoring compares it with ExpectedDeliveryDate to measure on-time delivery.
        builder.Property(po => po.ActualDeliveryDate)
            .HasColumnType("date");

        // Store the C# PurchaseOrderStatus enum as readable SQL strings ("Sent", "PartiallyReceived", ...)
        // instead of 0/1/2/3. HasMaxLength(20) maps to NVARCHAR(20) so Status can be indexed,
        // and the default makes every new order start as "Sent".
        builder.Property(po => po.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(PurchaseOrderStatus.Sent);

        // Optimistic concurrency token (SQL Server rowversion), updated automatically on every change.
        // If two users edit the same order at once (e.g. two receipts), the second SaveChanges throws
        // DbUpdateConcurrencyException instead of silently overwriting. Handle it with a fresh context + retry.
        builder.Property(po => po.RowVersion)
            .IsRowVersion();

        // Unique index: enforces the 1:1 relationship, so each approved PurchaseRequest
        // can produce at most ONE PurchaseOrder.
        builder.HasIndex(po => po.PurchaseRequestId)
            .IsUnique();

        // Performance index #1 (non-unique): speeds up dashboard queries
        // such as "pending purchase orders per company" (filtered by CompanyId + Status).
        builder.HasIndex(po => new { po.CompanyId, po.Status });

        // Performance index #2 (non-unique): speeds up supplier scoring,
        // which counts delivered orders per supplier (filtered by SupplierId + Status).
        builder.HasIndex(po => new { po.SupplierId, po.Status });

        // FK #1: 1 Company -> Many PurchaseOrders (unidirectional, Restrict)
        // CompanyId also feeds the Global Query Filter (ITenantEntity) that isolates each company's data.
        builder.HasOne(po => po.Company)
            .WithMany()
            .HasForeignKey(po => po.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #2: 1 PurchaseRequest -> 0..1 PurchaseOrder (one-to-one, Restrict)
        // Blocks hard-deleting a request that already produced an order.
        builder.HasOne(po => po.PurchaseRequest)
            .WithOne()
            .HasForeignKey<PurchaseOrder>(po => po.PurchaseRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #3: 1 Supplier -> Many PurchaseOrders (unidirectional, Restrict)
        // Suppliers are soft-deleted with IsActive = false, never hard-deleted.
        builder.HasOne(po => po.Supplier)
            .WithMany()
            .HasForeignKey(po => po.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #4: 1 Warehouse -> Many PurchaseOrders (unidirectional, Restrict)
        // The destination warehouse where the received goods will be stocked (IN movement).
        // Points to Team 1's Warehouses table (one-way dependency, never the opposite).
        builder.HasOne(po => po.Warehouse)
            .WithMany()
            .HasForeignKey(po => po.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #5: Audit user who created the order -> points to ApplicationUser.Id (IdentityUser<int>).
        // Explicit HasForeignKey is required because the column name is CreatedByUserId, not ApplicationUserId.
        // Restrict preserves audit history when employees leave (use IsActive = false instead).
        builder.HasOne(po => po.CreatedByUser)
            .WithMany()
            .HasForeignKey(po => po.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}