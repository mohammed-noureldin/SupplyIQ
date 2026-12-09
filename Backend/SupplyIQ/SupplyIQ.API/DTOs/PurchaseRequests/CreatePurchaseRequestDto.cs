using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.PurchaseRequests;

public class CreatePurchaseRequestDto
{
    [Range(1, int.MaxValue)]
    public int SupplierId { get; set; }

    [MaxLength(300)]
    public string? Notes { get; set; }

    [Required]
    [MinLength(1)]
    public List<CreatePurchaseRequestItemDto> Items { get; set; } = new();

    /// <summary>
    /// True: create directly as PendingApproval.
    /// False: save as Draft.
    /// </summary>
    public bool SubmitForApproval { get; set; }
}

public class CreatePurchaseRequestItemDto
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}
