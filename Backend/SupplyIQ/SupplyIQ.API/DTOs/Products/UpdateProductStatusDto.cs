using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SupplyIQ.API.DTOs.Products;

public class UpdateProductStatusDto
{
    [Required]
    [JsonRequired]
    public bool IsActive { get; set; }
}
