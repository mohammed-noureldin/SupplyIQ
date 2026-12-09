using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.GoodsReceipts;

/// <summary>
/// Request body for recording one delivery against an existing purchase order.
/// A receipt may contain a subset of the order lines to support partial deliveries.
/// </summary>
public class CreateGoodsReceiptDto
{
    [Range(1, int.MaxValue)]
    public int PurchaseOrderId { get; set; }

    [StringLength(300)]
    public string? Notes { get; set; }

    [Required, MinLength(1)]
    public List<CreateGoodsReceiptItemDto> Items { get; set; } = new();
}
