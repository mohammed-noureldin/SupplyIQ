using SupplyIQ.API.Common;
using SupplyIQ.API.DTOs.Recommendations;

namespace SupplyIQ.API.Services;

public interface IRecommendationService
{
    Task<ServiceResult<PagedResult<RecommendationDto>>>
        GetRecommendationsAsync(
            string? status = null,
            int page = 1,
            int pageSize = 20,
            CancellationToken ct = default);

    Task<ServiceResult<RecommendationDto>>
        GetRecommendationByIdAsync(
            int recommendationId,
            CancellationToken ct = default);

    Task<ServiceResult<RecommendationGenerationResultDto>>
        GenerateRecommendationsAsync(
            CancellationToken ct = default);

    Task<ServiceResult<RecommendationDto>>
        ApproveRecommendationAsync(
            int recommendationId,
            ApproveRecommendationDto dto,
            CancellationToken ct = default);

    Task<ServiceResult<RecommendationDto>>
        DismissRecommendationAsync(
            int recommendationId,
            CancellationToken ct = default);
}