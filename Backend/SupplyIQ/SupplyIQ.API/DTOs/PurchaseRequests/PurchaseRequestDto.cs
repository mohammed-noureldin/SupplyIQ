namespace SupplyIQ.API.DTOs.PurchaseRequests;

public class PurchaseRequestDto
{
    public int PurchaseRequestId { get; set; }

    public int SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;

    public int? RecommendationId { get; set; }

    public string Status { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public string? RejectionReason { get; set; }

    public int CreatedByUserId { get; set; }
    public string? CreatedByUserName { get; set; }

    public int? DecidedByUserId { get; set; }
    public string? DecidedByUserName { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }

    public int? PurchaseOrderId { get; set; }

    public List<PurchaseRequestItemDto> Items { get; set; } = new();
}

public class PurchaseRequestItemDto
{
    public int PurchaseRequestItemId { get; set; }
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
}
