namespace SupplyIQ.API.DTOs.Stock;

public class StockBalanceDto
{
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int MinStockLevel { get; set; }
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int QuantityOnHand { get; set; }
    public int TotalProductQuantity { get; set; }
    public bool IsLowStock { get; set; }
    public DateTime LastUpdated { get; set; }
}
