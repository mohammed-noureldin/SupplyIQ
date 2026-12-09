namespace SupplyIQ.API.DTOs.PurchaseOrders;

/// <summary>
/// Read-only response DTO for one line in a purchase order.
/// Quantity fields are cumulative across all partial receipts.
/// </summary>
public class PurchaseOrderItemDto
{
    public int PurchaseOrderItemId { get; set; }

    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;

    public int OrderedQty { get; set; }
    public int ReceivedQty { get; set; }
    public int DamagedQty { get; set; }
    public int UsableReceivedQty { get; set; }
    public int RemainingQty { get; set; }

    /// <summary>Price snapshot copied from SupplierProducts when the order was created.</summary>
    public decimal UnitCost { get; set; }

    /// <summary>OrderedQty multiplied by the historical UnitCost snapshot.</summary>
    public decimal LineTotal { get; set; }
}
