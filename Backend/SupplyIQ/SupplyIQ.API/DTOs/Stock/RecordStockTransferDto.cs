using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.Stock;

public class RecordStockTransferDto
{
    [Required]
    public int ProductId { get; set; }

    [Required]
    public int FromWarehouseId { get; set; }

    [Required]
    public int ToWarehouseId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Quantity must be greater than zero.")]
    public int Quantity { get; set; }

    [MaxLength(200)]
    public string? Reason { get; set; }
}
