
namespace SupplyIQ.API.DTOs.Recommendations;

/// <summary>
/// Read-only response DTO for a purchase recommendation.
/// Includes recommendation details, product information,
/// suggested supplier information, and related purchase documents.
/// </summary>
public class RecommendationDto
{
    public int RecommendationId { get; set; }

    // Product information
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;

    // Current inventory information
    public int CurrentStock { get; set; }
    public int MinStockLevel { get; set; }

    // Suggested purchase quantity
    public int SuggestedQuantity { get; set; }

    // Suggested supplier information
    public int? SuggestedSupplierId { get; set; }
    public string? SuggestedSupplierName { get; set; }
    public decimal? SuggestedUnitCost { get; set; }
    public int? SupplierLeadTimeDays { get; set; }

    // Recommendation calculations
    public decimal AvgDailyUsage { get; set; }
    public decimal? DaysUntilStockout { get; set; }
    public decimal? SupplierScore { get; set; }

    // Explanation and lifecycle
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    // Related purchase documents
    public int? PurchaseRequestId { get; set; }
    public int? PurchaseOrderId { get; set; }
}
