using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace SupplyIQ.API.Common;

/// <summary>
/// Shared helpers for pagination normalization, text normalization,
/// and SQL Server constraint violation inspection.
/// </summary>
internal static class ServiceHelpers
{
    public static (int Page, int PageSize) NormalizePagination(int page, int pageSize)
    {
        return (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
    }

    public static string? NormalizeOptionalText(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    public static bool IsUniqueConstraintViolation(DbUpdateException ex)
    {
        return FindSqlException(ex) is { Number: 2601 or 2627 };
    }

    public static bool IsForeignKeyViolation(DbUpdateException ex)
    {
        return FindSqlException(ex) is { Number: 547 };
    }

    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        IQueryable<T> query,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var (normalizedPage, normalizedPageSize) = NormalizePagination(page, pageSize);
        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        return new PagedResult<T>
        {
            Items = items,
            Page = normalizedPage,
            PageSize = normalizedPageSize,
            TotalCount = totalCount
        };
    }

    private static SqlException? FindSqlException(Exception? ex)
    {
        while (ex is not null)
        {
            if (ex is SqlException sqlEx)
            {
                return sqlEx;
            }

            ex = ex.InnerException;
        }

        return null;
    }
}
