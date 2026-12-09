using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.Purchasing;

public class SupplierProductDto
{
    public int SupplierProductId { get; set; }

    [Range(1, int.MaxValue,
        ErrorMessage = "A valid ProductId is required.")]
    public int ProductId { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string ProductCode { get; set; } = string.Empty;

    public string Unit { get; set; } = string.Empty;

    [Range(typeof(decimal), "0.01", "9999999999999999.99",
        ErrorMessage = "Unit cost must be greater than zero.")]
    public decimal UnitCost { get; set; }

    [Range(0, int.MaxValue,
        ErrorMessage = "Lead time cannot be negative.")]
    public int LeadTimeDays { get; set; }
}