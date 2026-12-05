using SupplyIQ.API.Common;
using SupplyIQ.API.Entities;

namespace SupplyIQ.API.Services;

/// <summary>
/// Shared inventory ledger engine contract for Team 1 (inventory endpoints) and Team 2 (procurement goods receipts).
/// </summary>
/// <remarks>
/// <para>Contract rules for all callers:</para>
/// <list type="number">
/// <item>
/// <description>
/// <strong>Unit of Work ownership:</strong> <c>StockService</c> <strong>never</strong> calls
/// <c>SaveChangesAsync()</c> and <strong>never</strong> calls <c>BeginTransactionAsync()</c>.
/// The caller (e.g., Team 2's <c>GoodsReceiptService</c> or Team 1's controllers) owns the
/// database transaction and commits via <c>SaveChangesAsync()</c>.
/// </description>
/// </item>
/// <item>
/// <description>
/// <strong>Navigation-property linking:</strong> Because <c>SaveChangesAsync()</c> has not run yet,
/// the returned <see cref="StockMovement.MovementId"/> is <c>0</c> until commit. Callers
/// <strong>must</strong> link related entities via navigation property
/// (<c>item.StockMovement = result.Data</c>), NOT by reading <c>MovementId</c>.
/// </description>
/// </item>
/// <item>
/// <description>
/// <strong>Concurrency retries:</strong> On <c>DbUpdateConcurrencyException</c>
/// (<c>StockBalance.RowVersion</c>), the caller <strong>must</strong> discard the
/// <c>DbContext</c> or reload tracked entities before retrying — retrying on the same stale
/// context will fail again.
/// </description>
/// </item>
/// <item>
/// <description>
/// <strong>First-insert race retries:</strong> On <c>DbUpdateException</c> (SQL error
/// <c>2601</c> or <c>2627</c>) caused by two simultaneous first-ever <c>IN</c>/<c>TRANSFER</c>
/// operations racing to create the same <c>(ProductId, WarehouseId)</c> balance row, callers
/// must retry with a fresh context or return <c>409 Conflict</c>.
/// </description>
/// </item>
/// </list>
/// </remarks>
public interface IStockService
{
    Task<ServiceResult<StockMovement>> RecordInAsync(
        int productId,
        int warehouseId,
        int quantity,
        string? reason = null,
        CancellationToken ct = default);

    Task<ServiceResult<StockMovement>> RecordOutAsync(
        int productId,
        int warehouseId,
        int quantity,
        string? reason = null,
        CancellationToken ct = default);

    Task<ServiceResult<StockMovement>> RecordTransferAsync(
        int productId,
        int fromWarehouseId,
        int toWarehouseId,
        int quantity,
        string? reason = null,
        CancellationToken ct = default);
}
