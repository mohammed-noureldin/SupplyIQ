namespace SupplyIQ.API.DTOs.PurchaseOrders;

/// <summary>
/// Read-only response DTO for a purchase order, including its supplier,
/// destination warehouse, creator, financial totals, and product lines.
/// </summary>
public class PurchaseOrderDto
{
    public int PurchaseOrderId { get; set; }
    public int PurchaseRequestId { get; set; }

    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;

    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;

    public DateTime OrderDate { get; set; }
    public DateOnly ExpectedDeliveryDate { get; set; }
    public DateOnly? ActualDeliveryDate { get; set; }

    /// <summary>Sent, PartiallyReceived, FullyReceived, or Cancelled.</summary>
    public string Status { get; set; } = string.Empty;

    public int CreatedByUserId { get; set; }
    public string CreatedByUserName { get; set; } = string.Empty;

    public int ItemsCount { get; set; }
    public int TotalOrderedQuantity { get; set; }
    public int TotalReceivedQuantity { get; set; }
    public int TotalDamagedQuantity { get; set; }
    public int TotalUsableReceivedQuantity { get; set; }
    public int TotalRemainingQuantity { get; set; }
    public decimal TotalAmount { get; set; }

    public IReadOnlyList<PurchaseOrderItemDto> Items { get; set; }
        = Array.Empty<PurchaseOrderItemDto>();
}
