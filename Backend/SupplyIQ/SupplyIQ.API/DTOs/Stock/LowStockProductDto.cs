namespace SupplyIQ.API.DTOs.Stock;

public class LowStockProductDto
{
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int MinStockLevel { get; set; }
    public int TotalQuantityOnHand { get; set; }
    public int WarehouseCount { get; set; }
}
