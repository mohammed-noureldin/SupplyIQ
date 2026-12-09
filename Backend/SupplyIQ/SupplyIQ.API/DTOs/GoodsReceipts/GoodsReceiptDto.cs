namespace SupplyIQ.API.DTOs.GoodsReceipts;

/// <summary>
/// Read-only goods-receipt response, with its purchase order, supplier, destination warehouse,
/// receiving employee, and received lines.
/// </summary>
public class GoodsReceiptDto
{
    public int GoodsReceiptId { get; set; }
    public int PurchaseOrderId { get; set; }
    public string PurchaseOrderStatus { get; set; } = string.Empty;

    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;

    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;

    public int ReceivedByUserId { get; set; }
    public string ReceivedByUserName { get; set; } = string.Empty;
    public DateTime ReceivedAt { get; set; }
    public string? Notes { get; set; }

    public int ItemsCount { get; set; }
    public int TotalReceivedQuantity { get; set; }
    public int TotalDamagedQuantity { get; set; }
    public int TotalUsableQuantity { get; set; }

    public IReadOnlyList<GoodsReceiptItemDto> Items { get; set; }
        = Array.Empty<GoodsReceiptItemDto>();
}
