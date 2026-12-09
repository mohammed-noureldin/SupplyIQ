using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Constants;
using SupplyIQ.API.DTOs.GoodsReceipts;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers.Purchasing;

[Route("api/[controller]")]
[Authorize]
public class GoodsReceiptsController : ApiControllerBase
{
    private const string ReadRoles =
        AppRoles.Manager + "," + AppRoles.PurchasingOfficer + "," + AppRoles.WarehouseKeeper;

    private readonly IGoodsReceiptService _goodsReceiptService;

    public GoodsReceiptsController(IGoodsReceiptService goodsReceiptService)
    {
        _goodsReceiptService = goodsReceiptService;
    }

    // All purchasing roles can inspect receipt history.
    [HttpGet]
    [Authorize(Roles = ReadRoles)]
    public async Task<IActionResult> GetGoodsReceipts(
        [FromQuery] int? purchaseOrderId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _goodsReceiptService.GetGoodsReceiptsAsync(
            purchaseOrderId,
            page,
            pageSize,
            ct);

        return FromServiceResult(result);
    }

    [HttpGet("{id:int}")]
    [Authorize(Roles = ReadRoles)]
    public async Task<IActionResult> GetGoodsReceiptById(
        int id,
        CancellationToken ct = default)
    {
        var result = await _goodsReceiptService.GetGoodsReceiptByIdAsync(id, ct);
        return FromServiceResult(result);
    }

    // Receiving is restricted to the WarehouseKeeper role per the Team Handover.
    [HttpPost]
    [Authorize(Roles = AppRoles.WarehouseKeeper)]
    public async Task<IActionResult> CreateGoodsReceipt(
        [FromBody] CreateGoodsReceiptDto dto,
        CancellationToken ct = default)
    {
        var result = await _goodsReceiptService.CreateGoodsReceiptAsync(dto, ct);

        return CreatedFromServiceResult(
            result,
            nameof(GetGoodsReceiptById),
            receipt => new { id = receipt.GoodsReceiptId });
    }
}
