using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities.Purchasing;
using SupplyIQ.API.Entities.Purchasing.Enums;

namespace SupplyIQ.API.Data.Configurations.Purchasing;

/// <summary>
/// Fluent API SQL Server configuration for Table 12: Recommendations.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Represents a reorder recommendation calculated for one product (suggested quantity, suggested supplier,
/// average daily usage, days until stockout, and supplier score) together with a human-readable reason.
/// Configures readable string enum storage, strict SQL CHECK constraints, decimal precision for the
/// calculated columns, a filtered unique index (one Open recommendation per product), a performance index,
/// and 3 Restrict foreign keys (Company, Product, optional SuggestedSupplier).
/// </summary>
public class RecommendationConfiguration : IEntityTypeConfiguration<Recommendation>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the Recommendation entity.</param>
    public void Configure(EntityTypeBuilder<Recommendation> builder)
    {
        // Map explicitly to "Recommendations" and attach database-level CHECK constraints:
        // 1. SuggestedQuantity must always be strictly positive (no point recommending a zero order).
        // 2. Status must be one of the 3 valid string labels even on direct SQL inserts.
        // 3. AvgDailyUsage and DaysUntilStockout can never be negative.
        // 4. SupplierScore (when present) is a score out of 100. NULL passes the CHECK automatically.
        builder.ToTable("Recommendations", t =>
        {
            t.HasCheckConstraint(
                "CK_Recommendations_SuggestedQuantity_Positive",
                "[SuggestedQuantity] > 0");

            t.HasCheckConstraint(
                "CK_Recommendations_Status_Valid",
                "[Status] IN ('Open', 'Approved', 'Dismissed')");

            t.HasCheckConstraint(
                "CK_Recommendations_AvgDailyUsage_NonNegative",
                "[AvgDailyUsage] >= 0");

            t.HasCheckConstraint(
                "CK_Recommendations_DaysUntilStockout_NonNegative",
                "[DaysUntilStockout] >= 0");

            t.HasCheckConstraint(
                "CK_Recommendations_SupplierScore_Range",
                "[SupplierScore] >= 0 AND [SupplierScore] <= 100");
        });

        // Define RecommendationId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(r => r.RecommendationId);

        // Average daily consumption: sum of OUT quantities in the last 30 days / 30 (TRANSFER is excluded).
        // DECIMAL(18,2) because the result is usually fractional (e.g. 4.37 units per day).
        builder.Property(r => r.AvgDailyUsage)
            .HasColumnType("decimal(18,2)");

        // Estimated days until the product runs out: total stock across all warehouses / AvgDailyUsage.
        // DECIMAL(9,1): one decimal place is enough for a day estimate (e.g. 4.0 days).
        builder.Property(r => r.DaysUntilStockout)
            .HasColumnType("decimal(9,1)");

        // Score of the suggested supplier out of 100 (price + on-time delivery + damage rate).
        // DECIMAL(5,2) fits 0.00 to 100.00. NULL when no supplier could be suggested.
        builder.Property(r => r.SupplierScore)
            .HasColumnType("decimal(5,2)");

        // Human-readable explanation of why this quantity/supplier was suggested.
        // IsRequired() maps to NOT NULL: every recommendation must be explainable. Capped at NVARCHAR(300).
        builder.Property(r => r.Reason)
            .IsRequired()
            .HasMaxLength(300);

        // Store the C# RecommendationStatus enum as readable SQL strings ("Open", "Approved", "Dismissed")
        // instead of 0/1/2. HasMaxLength(20) maps to NVARCHAR(20) so Status can be indexed,
        // and the default makes every new recommendation start as "Open".
        builder.Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(RecommendationStatus.Open);

        // Creation timestamp (UTC). SQL Server stamps it automatically if the app doesn't provide a value.
        builder.Property(r => r.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        // Filtered unique index: at most ONE Open recommendation per product per company.
        // Approved/Dismissed rows are excluded by the filter, so history is kept and a new Open
        // recommendation can be created for the same product later.
        builder.HasIndex(r => new { r.CompanyId, r.ProductId })
            .IsUnique()
            .HasFilter("[Status] = 'Open'");

        // Performance index (non-unique): speeds up the recommendations screen and status filters
        // scoped by CompanyId (Global Query Filter) and Status.
        builder.HasIndex(r => new { r.CompanyId, r.Status });

        // FK #1: 1 Company -> Many Recommendations (unidirectional, Restrict)
        // CompanyId also feeds the Global Query Filter (ITenantEntity) that isolates each company's data.
        builder.HasOne(r => r.Company)
            .WithMany()
            .HasForeignKey(r => r.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #2: 1 Product -> Many Recommendations (unidirectional, Restrict)
        // Points to Team 1's Products table (one-way dependency, never the opposite).
        // Blocks hard-deleting a product that has recommendation history.
        builder.HasOne(r => r.Product)
            .WithMany()
            .HasForeignKey(r => r.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #3: Optional suggested Supplier (NULL when no supplier sells this product).
        // Suppliers are soft-deleted with IsActive = false, never hard-deleted.
        builder.HasOne(r => r.SuggestedSupplier)
            .WithMany()
            .HasForeignKey(r => r.SuggestedSupplierId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}