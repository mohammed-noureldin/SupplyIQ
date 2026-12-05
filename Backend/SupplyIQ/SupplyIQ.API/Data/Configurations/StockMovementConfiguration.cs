using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Data.Configurations;

/// <summary>
/// Fluent API SQL Server configuration for Table 9: StockMovements.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Configures readable string enum storage, strict IN/OUT/TRANSFER SQL CHECK constraints,
/// reporting/analytics indexes, and 5 Restrict foreign keys (including dual nullable Warehouse FKs).
/// </summary>
public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the StockMovement entity.</param>
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        // Map explicitly to "StockMovements" and attach database-level CHECK constraints:
        // 1. Quantity must always be strictly positive (MovementType determines add vs. subtract).
        // 2. MovementType must be one of the 3 valid string labels even on direct SQL inserts.
        // 3. Warehouse columns must match MovementType rules (and TRANSFER cannot use the same warehouse twice).
        builder.ToTable("StockMovements", t =>
        {
            t.HasCheckConstraint(
                "CK_StockMovements_Quantity_Positive",
                "[Quantity] > 0");

            t.HasCheckConstraint(
                "CK_StockMovements_MovementType_Valid",
                "[MovementType] IN ('IN', 'OUT', 'TRANSFER')");

            t.HasCheckConstraint(
                "CK_StockMovements_Warehouses_ByType",
                "([MovementType] = 'IN' AND [FromWarehouseId] IS NULL AND [ToWarehouseId] IS NOT NULL) " +
                "OR ([MovementType] = 'OUT' AND [FromWarehouseId] IS NOT NULL AND [ToWarehouseId] IS NULL) " +
                "OR ([MovementType] = 'TRANSFER' AND [FromWarehouseId] IS NOT NULL AND [ToWarehouseId] IS NOT NULL AND [FromWarehouseId] <> [ToWarehouseId])");
        });

        // Define StockMovementId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(m => m.StockMovementId);

        // Store C# MovementType enum as readable SQL strings ("IN", "OUT", "TRANSFER") instead of 0/1/2.
        // HasMaxLength(20) maps to NVARCHAR(20) instead of NVARCHAR(MAX) so MovementType can be indexed.
        builder.Property(m => m.MovementType)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20);

        // Optional external document code (e.g., "GR-104", "PO-2026-08"); omits .IsRequired() for NULL support
        builder.Property(m => m.Reference)
            .HasMaxLength(100);

        // Optional human-readable reason or warehouse memo; omits .IsRequired() for NULL support
        builder.Property(m => m.Notes)
            .HasMaxLength(500);

        // SQL-level UTC timestamp default matching all other audit/creation timestamps
        builder.Property(m => m.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Performance index #1 (non-unique): accelerates paginated audit log views and date-range reports
        // scoped by CompanyId (Global Query Filter) and sorted by CreatedAt.
        builder.HasIndex(m => new { m.CompanyId, m.CreatedAt });

        // Performance index #2 (non-unique): accelerates product movement history and Team 2's
        // 30-day average daily OUT consumption calculation without scanning the entire ledger.
        builder.HasIndex(m => new { m.CompanyId, m.ProductId, m.MovementType, m.CreatedAt });

        // FK #1: 1 Company -> Many StockMovements (unidirectional, Restrict)
        builder.HasOne(m => m.Company)
            .WithMany()
            .HasForeignKey(m => m.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #2: 1 Product -> Many StockMovements (unidirectional, Restrict)
        // Blocks hard-deleting any product that has movement history.
        builder.HasOne(m => m.Product)
            .WithMany()
            .HasForeignKey(m => m.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #3: Optional source Warehouse (required for OUT and TRANSFER; NULL for IN)
        // Explicitly wired to FromWarehouseId so EF Core keeps both Warehouse FKs cleanly separated.
        builder.HasOne(m => m.FromWarehouse)
            .WithMany()
            .HasForeignKey(m => m.FromWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #4: Optional destination Warehouse (required for IN and TRANSFER; NULL for OUT)
        // Explicitly wired to ToWarehouseId pointing to the same Warehouses table.
        builder.HasOne(m => m.ToWarehouse)
            .WithMany()
            .HasForeignKey(m => m.ToWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #5: Audit user who logged the movement -> points to ApplicationUser.Id (from IdentityUser<int>).
        // Explicit HasForeignKey is required because the column name is CreatedByUserId, not ApplicationUserId.
        // DeleteBehavior.Restrict preserves audit history when employees leave (use IsActive = false instead).
        builder.HasOne(m => m.CreatedByUser)
            .WithMany()
            .HasForeignKey(m => m.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
