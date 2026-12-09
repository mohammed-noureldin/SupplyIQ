using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Constants;
using SupplyIQ.API.Controllers;
using SupplyIQ.API.DTOs.PurchaseRequests;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers.Purchasing;

[Route("api/[controller]")]
[Authorize]
public class PurchaseRequestsController : ApiControllerBase
{
    private readonly IPurchaseRequestService _purchaseRequestService;

    public PurchaseRequestsController(
        IPurchaseRequestService purchaseRequestService)
    {
        _purchaseRequestService = purchaseRequestService;
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Manager + "," + AppRoles.PurchasingOfficer)]
    public async Task<IActionResult> GetPurchaseRequests(
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _purchaseRequestService.GetPurchaseRequestsAsync(
            status,
            page,
            pageSize,
            ct);

        return FromServiceResult(result);
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = AppRoles.Manager + "," + AppRoles.PurchasingOfficer)]
    public async Task<IActionResult> GetPurchaseRequestById(
        int id,
        CancellationToken ct = default)
    {
        var result = await _purchaseRequestService.GetPurchaseRequestByIdAsync(
            id,
            ct);

        return FromServiceResult(result);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Manager + "," + AppRoles.PurchasingOfficer)]
    public async Task<IActionResult> CreatePurchaseRequest(
        [FromBody] CreatePurchaseRequestDto dto,
        CancellationToken ct = default)
    {
        var result = await _purchaseRequestService.CreatePurchaseRequestAsync(
            dto,
            ct);

        return CreatedFromServiceResult(
            result,
            nameof(GetPurchaseRequestById),
            request => new { id = request.PurchaseRequestId });
    }

    [HttpPost("{id:int}/submit")]
    [Authorize(Roles = AppRoles.Manager + "," + AppRoles.PurchasingOfficer)]
    public async Task<IActionResult> SubmitPurchaseRequest(
        int id,
        CancellationToken ct = default)
    {
        var result = await _purchaseRequestService.SubmitPurchaseRequestAsync(
            id,
            ct);

        return FromServiceResult(result);
    }

    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> ApprovePurchaseRequest(
        int id,
        [FromBody] ApprovePurchaseRequestDto dto,
        CancellationToken ct = default)
    {
        var result = await _purchaseRequestService.ApprovePurchaseRequestAsync(
            id,
            dto,
            ct);

        return FromServiceResult(result);
    }

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> RejectPurchaseRequest(
        int id,
        [FromBody] RejectPurchaseRequestDto dto,
        CancellationToken ct = default)
    {
        var result = await _purchaseRequestService.RejectPurchaseRequestAsync(
            id,
            dto,
            ct);

        return FromServiceResult(result);
    }
}
