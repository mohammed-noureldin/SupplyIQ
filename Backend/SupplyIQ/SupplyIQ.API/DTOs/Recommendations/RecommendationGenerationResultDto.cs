namespace SupplyIQ.API.DTOs.Recommendations;

public class RecommendationGenerationResultDto
{
    public int CreatedCount { get; set; }

    public int SkippedExistingCount { get; set; }

    public DateTime GeneratedAtUtc { get; set; }

    public IReadOnlyList<RecommendationDto> CreatedRecommendations
    { get; set; } = Array.Empty<RecommendationDto>();
}