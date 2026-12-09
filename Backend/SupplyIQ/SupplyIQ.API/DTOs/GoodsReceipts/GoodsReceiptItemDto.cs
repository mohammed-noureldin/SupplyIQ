namespace SupplyIQ.API.DTOs.GoodsReceipts;

/// <summary>
/// Read-only receipt line, including the purchase-order snapshot and current cumulative quantities.
/// </summary>
public class GoodsReceiptItemDto
{
    public int GoodsReceiptItemId { get; set; }
    public int PurchaseOrderItemId { get; set; }
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;

    public int OrderedQty { get; set; }
    public int ReceivedQty { get; set; }
    public int DamagedQty { get; set; }
    public int UsableReceivedQty { get; set; }

    /// <summary>Current cumulative values on the associated PurchaseOrderItem.</summary>
    public int CumulativeReceivedQty { get; set; }
    public int CumulativeDamagedQty { get; set; }
    public int RemainingQty { get; set; }

    /// <summary>Historical unit-cost snapshot copied to the purchase order.</summary>
    public decimal UnitCost { get; set; }

    public int? StockMovementId { get; set; }
    public int? StockMovementQuantity { get; set; }
}
