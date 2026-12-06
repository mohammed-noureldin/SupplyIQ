using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities.Purchasing;
using SupplyIQ.API.Entities.Purchasing.Enums;

namespace SupplyIQ.API.Data.Configurations.Purchasing;

/// <summary>
/// Fluent API SQL Server configuration for Table 13: PurchaseRequests.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Represents a purchase request created by a PurchasingOfficer that waits for the Manager's approval
/// (Draft -> PendingApproval -> Approved | Rejected). Configures readable string enum storage with a strict
/// SQL CHECK constraint, UTC timestamps, a filtered unique index on RecommendationId, a performance index,
/// and 5 Restrict foreign keys (including dual User FKs for creator and decider).
/// </summary>
public class PurchaseRequestConfiguration : IEntityTypeConfiguration<PurchaseRequest>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the PurchaseRequest entity.</param>
    public void Configure(EntityTypeBuilder<PurchaseRequest> builder)
    {
        // Map explicitly to "PurchaseRequests" and attach a database-level CHECK constraint so
        // Status must be one of the 4 valid string labels even on direct SQL inserts.
        builder.ToTable("PurchaseRequests", t =>
        {
            t.HasCheckConstraint(
                "CK_PurchaseRequests_Status_Valid",
                "[Status] IN ('Draft', 'PendingApproval', 'Approved', 'Rejected')");
        });

        // Define PurchaseRequestId as the Primary Key (INT IDENTITY(1,1))
        builder.HasKey(pr => pr.PurchaseRequestId);

        // Store the C# PurchaseRequestStatus enum as readable SQL strings ("Draft", "PendingApproval", ...)
        // instead of 0/1/2/3. HasMaxLength(20) maps to NVARCHAR(20) so Status can be indexed,
        // and the default makes every new request start as "Draft".
        builder.Property(pr => pr.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(PurchaseRequestStatus.Draft);

        // Optional note written by the purchasing officer; omits .IsRequired() so the column allows NULL.
        builder.Property(pr => pr.Notes)
            .HasMaxLength(300);

        // Optional reason written by the Manager; stays NULL unless the request is Rejected.
        // The service must require it when rejecting.
        builder.Property(pr => pr.RejectionReason)
            .HasMaxLength(300);

        // Creation timestamp (UTC). SQL Server stamps it automatically if the app doesn't provide a value.
        builder.Property(pr => pr.CreatedAt)
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        // Decision timestamp (UTC), NULL until the Manager approves or rejects the request.
        builder.Property(pr => pr.DecidedAt)
            .HasColumnType("datetime2");

        // Filtered unique index: one Recommendation can create at most ONE PurchaseRequest.
        // The filter excludes NULLs because SQL Server would otherwise allow only ONE NULL in a unique index,
        // and many requests are created manually without any Recommendation.
        builder.HasIndex(pr => pr.RecommendationId)
            .IsUnique()
            .HasFilter("[RecommendationId] IS NOT NULL");

        // Performance index (non-unique): speeds up the pending-approvals screen and status filters
        // scoped by CompanyId (Global Query Filter) and Status.
        builder.HasIndex(pr => new { pr.CompanyId, pr.Status });

        // FK #1: 1 Company -> Many PurchaseRequests (unidirectional, Restrict)
        // CompanyId also feeds the Global Query Filter (ITenantEntity) that isolates each company's data.
        builder.HasOne(pr => pr.Company)
            .WithMany()
            .HasForeignKey(pr => pr.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #2: 1 Supplier -> Many PurchaseRequests (unidirectional, Restrict)
        // Suppliers are soft-deleted with IsActive = false, never hard-deleted.
        builder.HasOne(pr => pr.Supplier)
            .WithMany()
            .HasForeignKey(pr => pr.SupplierId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #3: Optional source Recommendation (0..1 -> Many, Restrict)
        // NULL when the request was created manually; set when it was generated from a Recommendation.
        // Uniqueness is enforced by the filtered index above.
        builder.HasOne(pr => pr.Recommendation)
            .WithMany()
            .HasForeignKey(pr => pr.RecommendationId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #4: User who created the request -> points to ApplicationUser.Id (IdentityUser<int>).
        // Explicit HasForeignKey is required because the column name is CreatedByUserId, not ApplicationUserId.
        // Both User FKs MUST be Restrict, otherwise SQL Server rejects the migration with "multiple cascade paths".
        builder.HasOne(pr => pr.CreatedByUser)
            .WithMany()
            .HasForeignKey(pr => pr.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // FK #5: Optional Manager who approved or rejected the request (NULL while Draft/PendingApproval).
        // Explicitly wired to DecidedByUserId so EF Core keeps both User FKs cleanly separated.
        // Restrict preserves audit history when employees leave (use IsActive = false instead).
        builder.HasOne(pr => pr.DecidedByUser)
            .WithMany()
            .HasForeignKey(pr => pr.DecidedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}