using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Entities.Enums;

namespace SupplyIQ.API.Data.Configurations;

/// <summary>
/// Fluent API SQL Server configuration for Table 1: Companies.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Defines physical table name, primary key, column lengths, unique email index, status CHECK constraint, and SQL defaults.
/// </summary>
public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the Company entity.</param>
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        // Map this entity explicitly to the "Companies" table in SQL Server with Status CHECK constraint
        builder.ToTable("Companies", t =>
        {
            t.HasCheckConstraint(
                "CK_Companies_Status_Valid",
                "[Status] IN ('Active', 'Suspended')");
        });

        // Define CompanyId as the Primary Key (SQL Server creates INT IDENTITY(1,1) automatically)
        builder.HasKey(c => c.CompanyId);

        // Required company name; capped at 100 chars per contract
        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(100);

        // Required email; capped at 150 chars per contract
        builder.Property(c => c.Email)
            .IsRequired()
            .HasMaxLength(150);

        // Global unique index: prevents two separate tenant companies from registering with the same email
        // Note: SQL Server requires a fixed max length (150) before allowing a UNIQUE index on a string column
        builder.HasIndex(c => c.Email)
            .IsUnique();

        // Store CompanyStatus enum as readable SQL string ("Active", "Suspended") with Active default
        builder.Property(c => c.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(CompanyStatus.Active);

        // SQL-level UTC timestamp default so rows inserted directly in SSMS still receive a valid UTC date
        builder.Property(c => c.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");
    }
}
