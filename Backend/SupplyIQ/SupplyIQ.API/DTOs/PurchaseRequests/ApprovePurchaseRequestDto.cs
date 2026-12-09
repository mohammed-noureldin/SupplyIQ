using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.PurchaseRequests;

public class ApprovePurchaseRequestDto
{
    [Range(1, int.MaxValue)]
    public int WarehouseId { get; set; }
}
