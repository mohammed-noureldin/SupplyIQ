namespace SupplyIQ.API.DTOs.Stock;

public class StockMovementDto
{
    public int MovementId { get; set; }
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int? FromWarehouseId { get; set; }
    public string? FromWarehouseName { get; set; }
    public int? ToWarehouseId { get; set; }
    public string? ToWarehouseName { get; set; }
    public string MovementType { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public DateTime MovementDate { get; set; }
    public string? Reason { get; set; }
    public int CreatedByUserId { get; set; }
    public string CreatedByUserName { get; set; } = string.Empty;
}
