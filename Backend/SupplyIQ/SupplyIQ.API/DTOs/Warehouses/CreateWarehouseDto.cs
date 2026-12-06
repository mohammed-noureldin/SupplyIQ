using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.Warehouses;

public class CreateWarehouseDto
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? Location { get; set; }

    public bool IsActive { get; set; } = true;
}
