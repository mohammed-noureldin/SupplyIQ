using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.Stock;

public class RecordStockOutDto
{
    [Required]
    public int ProductId { get; set; }

    [Required]
    public int WarehouseId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Quantity must be greater than zero.")]
    public int Quantity { get; set; }

    [MaxLength(200)]
    public string? Reason { get; set; }
}
