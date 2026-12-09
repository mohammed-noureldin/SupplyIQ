using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Constants;
using SupplyIQ.API.Controllers;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers.Purchasing;

[Route("api/[controller]")]
[Authorize]
public class PurchaseOrdersController : ApiControllerBase
{
    private readonly IPurchaseOrderService _purchaseOrderService;

    public PurchaseOrdersController(
        IPurchaseOrderService purchaseOrderService)
    {
        _purchaseOrderService = purchaseOrderService;
    }

    // Manager, PurchasingOfficer, and WarehouseKeeper can view orders.
    // WarehouseKeeper needs read access for the receiving workflow in the next phase.
    [HttpGet]
    [Authorize(Roles = AppRoles.Manager + "," + AppRoles.PurchasingOfficer + "," + AppRoles.WarehouseKeeper)]
    public async Task<IActionResult> GetPurchaseOrders(
        [FromQuery] string? status = null,
        [FromQuery] int? supplierId = null,
        [FromQuery] int? warehouseId = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _purchaseOrderService.GetPurchaseOrdersAsync(
            status,
            supplierId,
            warehouseId,
            search,
            page,
            pageSize,
            ct);

        return FromServiceResult(result);
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = AppRoles.Manager + "," + AppRoles.PurchasingOfficer + "," + AppRoles.WarehouseKeeper)]
    public async Task<IActionResult> GetPurchaseOrderById(
        int id,
        CancellationToken ct = default)
    {
        var result = await _purchaseOrderService.GetPurchaseOrderByIdAsync(
            id,
            ct);

        return FromServiceResult(result);
    }

    // Cancellation follows the existing purchasing UI permission rule.
    // A WarehouseKeeper can receive an order but cannot cancel it.
    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = AppRoles.Manager + "," + AppRoles.PurchasingOfficer)]
    public async Task<IActionResult> CancelPurchaseOrder(
        int id,
        CancellationToken ct = default)
    {
        var result = await _purchaseOrderService.CancelPurchaseOrderAsync(
            id,
            ct);

        return FromServiceResult(result);
    }
}
