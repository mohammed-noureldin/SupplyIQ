using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.GoodsReceipts;

/// <summary>
/// One purchase-order line received in this delivery.
/// ReceivedQty includes damaged units; only the usable quantity enters stock.
/// </summary>
public class CreateGoodsReceiptItemDto
{
    [Range(1, int.MaxValue)]
    public int PurchaseOrderItemId { get; set; }

    [Range(1, int.MaxValue)]
    public int ReceivedQty { get; set; }

    [Range(0, int.MaxValue)]
    public int DamagedQty { get; set; }
}
