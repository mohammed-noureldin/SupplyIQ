using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.Recommendations;

public class ApproveRecommendationDto
{
    [Range(1, int.MaxValue)]
    public int WarehouseId { get; set; }
}