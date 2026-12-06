using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.Products;

public class CreateProductDto
{
    [Required]
    public int CategoryId { get; set; }

    [Required, MaxLength(50)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? Barcode { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [Required, MaxLength(20)]
    public string Unit { get; set; } = "Piece";

    [Range(typeof(decimal), "0", "9999999999999999.99", ErrorMessage = "Price must be non-negative.")]
    public decimal Price { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "MinStockLevel must be non-negative.")]
    public int MinStockLevel { get; set; }

    public bool IsActive { get; set; } = true;
}
