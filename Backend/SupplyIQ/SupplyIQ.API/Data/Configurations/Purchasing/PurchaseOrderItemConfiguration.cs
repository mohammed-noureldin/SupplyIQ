using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities.Purchasing;

namespace SupplyIQ.API.Data.Configurations.Purchasing;

/// <summary>
/// Fluent API SQL Server configuration for Table 16: PurchaseOrderItems.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Represents one line of a purchase order (one product, its ordered quantity, and the cumulative
/// received/damaged quantities across all partial deliveries). Configures quantity CHECK constraints,
/// a decimal price column, a unique (order, product) index, and 3 foreign keys:
/// 2 Restrict (Company, Product) and 1 Cascade (PurchaseOrder header).
/// </summary>
public class PurchaseOrderItemConfiguration : IEntityTypeConfiguration<PurchaseOrderItem>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the PurchaseOrderItem entity.</param>
    public void Configure(EntityTypeBuilder<PurchaseOrderItem> builder)
    {
        // Map explicitly to "PurchaseOrderItems" and attach database-level CHECK constraints:
        // 1. OrderedQty must always be strictly positive (a line must order something).
        // 2. ReceivedQty is cumulative across partial receipts: never negative, never above what was ordered.
        // 3. DamagedQty is a part of ReceivedQty: never negative, never above what was received.
        // 4. UnitCost is a price snapshot copied from SupplierProducts, so it follows the same rule (> 0).
        builder.ToTable("PurchaseOrderItems", t =>
        {
            t.HasCheckConstraint(
                "CK_PurchaseOrderItems_OrderedQty_Positive",
                "[OrderedQty] > 0");

            t.HasCheckConstraint(
                "CK_PurchaseOrderItems_ReceivedQty_NonNegative",
                "[ReceivedQty] >= 0");

            t.HasCheckConstraint(
                "CK_PurchaseOrderItems_ReceivedQty_LteOrdered",
                "[ReceivedQty] <= [OrderedQty]");

            t.HasCheckConstraint(
                "CK_PurchaseOrderItems_DamagedQty_NonNegative",
                "[DamagedQty] >= 0");

            t.HasCheckConstraint(
                "CK_PurchaseOrderItems_DamagedQty_LteReceived",
                "[DamagedQty] <= [ReceivedQty]");

            t.HasCheckConstraint(
                "CK_PurchaseOrderItems_UnitCost_Positive",
                "[UnitCost] > 0");
        });

        // Define PurchaseOrderItemId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(poi => poi.PurchaseOrderItemId);

        // SQL-level default of 0: a new order line starts with nothing received.
        // Updated by the receiving service on every goods receipt (running total, not per-delivery).
        builder.Property(poi => poi.ReceivedQty)
            .HasDefaultValue(0);

        // SQL-level default of 0: a new order line starts with nothing damaged.
        // Also a running total across all deliveries, and always a part of ReceivedQty.
        builder.Property(poi => poi.DamagedQty)
            .HasDefaultValue(0);

        // Money column: DECIMAL(18,2). A snapshot of SupplierProducts.UnitCost at the time of the order,
        // so later price changes by the supplier never rewrite the history of existing orders.
        builder.Property(poi => poi.UnitCost)
            .HasColumnType("decimal(18,2)");

        // Unique composite index (non-FK): the same product cannot appear twice in the same PurchaseOrder.
        // To order more of a product, increase the OrderedQty of the existing line instead.
        builder.HasIndex(poi => new { poi.PurchaseOrderId, poi.ProductId })
            .IsUnique();

        // FK #1: 1 Company -> Many PurchaseOrderItems (unidirectional, Restrict)
        // CompanyId also feeds the Global Query Filter (ITenantEntity) that isolates each company's data.
        builder.HasOne(poi => poi.Company)
            .WithMany()
            .HasForeignKey(poi => poi.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #2: 1 PurchaseOrder (header) -> Many PurchaseOrderItems (bidirectional via po.Items, Cascade)
        // The only Cascade in this table: a line cannot exist without its order, so deleting
        // an order removes its lines. Safe because no other cascade path reaches this table.
        builder.HasOne(poi => poi.PurchaseOrder)
            .WithMany(po => po.Items)
            .HasForeignKey(poi => poi.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // FK #3: 1 Product -> Many PurchaseOrderItems (unidirectional, Restrict)
        // Points to Team 1's Products table (one-way dependency, never the opposite).
        // Blocks hard-deleting a product that appears in any order.
        builder.HasOne(poi => poi.Product)
            .WithMany()
            .HasForeignKey(poi => poi.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}