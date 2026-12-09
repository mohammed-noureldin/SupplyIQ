using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.PurchaseRequests;

public class RejectPurchaseRequestDto
{
    [Required]
    [StringLength(300, MinimumLength = 1)]
    public string RejectionReason { get; set; } = string.Empty;
}
