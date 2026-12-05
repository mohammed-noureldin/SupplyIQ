using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Data.Configurations;

/// <summary>
/// Fluent API SQL Server configuration for Table 2: ApplicationUser (AspNetUsers).
/// Layers SupplyIQ's custom columns, tenant-scoped unique email index, and foreign key
/// delete rules on top of ASP.NET Core Identity's built-in base configuration.
/// Automatically discovered by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// </summary>
public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to configure SQL Server rules on ApplicationUser.</param>
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        // NOTE: Table name ("AspNetUsers") and Primary Key (Id) are already configured
        // automatically by IdentityDbContext in base.OnModelCreating(modelBuilder).

        // Required employee display name; capped at 100 chars per contract
        builder.Property(u => u.FullName)
            .IsRequired()
            .HasMaxLength(100);

        // Intentionally retained at ASP.NET Core Identity's standard 256-char length (over the PDF's 150)
        // to stay aligned with Identity's built-in Email, NormalizedEmail, and UserName columns.
        builder.Property(u => u.Email)
            .IsRequired()
            .HasMaxLength(256);

        // Emails are globally unique across the entire system because ASP.NET Core Identity enforces
        // RequireUniqueEmail = true with UserName = Email, and login uses email alone without a CompanyId.
        // This composite (CompanyId, Email) unique index acts as an extra tenant-level safeguard
        // (and speeds up tenant-filtered user lookups), not the primary uniqueness boundary.
        builder.HasIndex(u => new { u.CompanyId, u.Email })
            .IsUnique();

        // SQL-level default (BIT DEFAULT 1) so new accounts start active even on direct SQL inserts
        builder.Property(u => u.IsActive)
            .HasDefaultValue(true);

        // SQL-level UTC timestamp default matching Company.CreatedAt
        builder.Property(u => u.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // One-to-Many relationship: 1 Company -> Many ApplicationUsers
        // DeleteBehavior.Restrict prevents deleting a company that still has users
        // and avoids SQL Server's "multiple cascade paths" migration error.
        builder.HasOne(u => u.Company)
            .WithMany(c => c.Users)
            .HasForeignKey(u => u.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
