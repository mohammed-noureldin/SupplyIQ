using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Constants;
using SupplyIQ.API.DTOs.Recommendations;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class RecommendationsController : ApiControllerBase
{
    private readonly IRecommendationService _recommendationService;

    public RecommendationsController(
        IRecommendationService recommendationService)
    {
        _recommendationService = recommendationService;
    }

    // GET: api/Recommendations
    [HttpGet]
    public async Task<IActionResult> GetRecommendations(
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _recommendationService.GetRecommendationsAsync(
            status,
            page,
            pageSize,
            ct);

        return FromServiceResult(result);
    }

    // GET: api/Recommendations/5
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetRecommendationById(
        int id,
        CancellationToken ct = default)
    {
        var result =
            await _recommendationService.GetRecommendationByIdAsync(
                id,
                ct);

        return FromServiceResult(result);
    }

    // POST: api/Recommendations/generate
    // Manager and Purchasing Officer can generate recommendations.
    [HttpPost("generate")]
    [Authorize(Roles = AppRoles.Manager + "," + AppRoles.PurchasingOfficer)]
    public async Task<IActionResult> GenerateRecommendations(
        CancellationToken ct = default)
    {
        var result =
            await _recommendationService.GenerateRecommendationsAsync(ct);

        return FromServiceResult(result);
    }

    // POST: api/Recommendations/5/approve
    // Only Manager can approve.
    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> ApproveRecommendation(
        int id,
        [FromBody] ApproveRecommendationDto dto,
        CancellationToken ct = default)
    {
        var result =
            await _recommendationService.ApproveRecommendationAsync(
                id,
                dto,
                ct);

        return FromServiceResult(result);
    }

    // POST: api/Recommendations/5/dismiss
    // Only Manager can dismiss.
    [HttpPost("{id:int}/dismiss")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> DismissRecommendation(
        int id,
        CancellationToken ct = default)
    {
        var result =
            await _recommendationService.DismissRecommendationAsync(
                id,
                ct);

        return FromServiceResult(result);
    }
}