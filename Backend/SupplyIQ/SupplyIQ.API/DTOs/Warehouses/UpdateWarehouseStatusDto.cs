using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SupplyIQ.API.DTOs.Warehouses;

public class UpdateWarehouseStatusDto
{
    [Required]
    [JsonRequired]
    public bool IsActive { get; set; }
}
