using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Data.Configurations;

/// <summary>
/// Fluent API SQL Server configuration for Table 1: Companies.
/// Automatically discovered and executed by AppDbContext.OnModelCreating via ApplyConfigurationsFromAssembly.
/// Defines physical table name, primary key, column lengths, unique email index, and SQL defaults.
/// </summary>
public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    /// <summary>
    /// Called by EF Core when building the database model (during migrations and startup).
    /// </summary>
    /// <param name="builder">EF Core builder used to define SQL Server rules on the Company entity.</param>
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        // Map this entity explicitly to the "Companies" table in SQL Server
        builder.ToTable("Companies");

        // Define CompanyId as the Primary Key (SQL Server creates INT IDENTITY(1,1) automatically)
        builder.HasKey(c => c.CompanyId);

        // Required company name; capped at 150 chars instead of EF Core's wasteful NVARCHAR(MAX) default
        builder.Property(c => c.Name)
            .IsRequired()
            .HasMaxLength(150);

        // Required email; 256 chars matches ASP.NET Core Identity's standard email column size
        builder.Property(c => c.Email)
            .IsRequired()
            .HasMaxLength(256);

        // Global unique index: prevents two separate tenant companies from registering with the same email
        // Note: SQL Server requires a fixed max length (256) before allowing a UNIQUE index on a string column
        builder.HasIndex(c => c.Email)
            .IsUnique();

        // SQL-level default (BIT DEFAULT 1) so even direct SQL inserts outside C# start active
        builder.Property(c => c.IsActive)
            .HasDefaultValue(true);

        // SQL-level UTC timestamp default so rows inserted directly in SSMS still receive a valid UTC date
        builder.Property(c => c.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");
    }
}
