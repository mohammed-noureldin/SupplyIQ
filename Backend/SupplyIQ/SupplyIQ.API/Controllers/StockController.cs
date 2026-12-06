using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Constants;
using SupplyIQ.API.DTOs.Stock;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class StockController : ApiControllerBase
{
    private readonly IStockManagementService _stockManagementService;

    public StockController(IStockManagementService stockManagementService)
    {
        _stockManagementService = stockManagementService;
    }

    [HttpGet("balances")]
    public async Task<IActionResult> GetBalances(
        [FromQuery] int? productId = null,
        [FromQuery] int? warehouseId = null,
        [FromQuery] bool? lowStockOnly = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _stockManagementService.GetBalancesAsync(
            productId,
            warehouseId,
            lowStockOnly,
            page,
            pageSize,
            ct);

        return FromServiceResult(result);
    }

    [HttpGet("low-stock")]
    public async Task<IActionResult> GetLowStockProducts(
        [FromQuery] string? search = null,
        [FromQuery] int? categoryId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _stockManagementService.GetLowStockProductsAsync(
            search,
            categoryId,
            page,
            pageSize,
            ct);

        return FromServiceResult(result);
    }

    [HttpGet("movements")]
    public async Task<IActionResult> GetMovements(
        [FromQuery] int? productId = null,
        [FromQuery] int? warehouseId = null,
        [FromQuery] string? movementType = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await _stockManagementService.GetMovementsAsync(
            productId,
            warehouseId,
            movementType,
            fromDate,
            toDate,
            page,
            pageSize,
            ct);

        return FromServiceResult(result);
    }

    [HttpPost("in")]
    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.WarehouseKeeper}")]
    public async Task<IActionResult> RecordIn(
        [FromBody] RecordStockInDto dto,
        CancellationToken ct = default)
    {
        var result = await _stockManagementService.RecordInAsync(dto, ct);
        return FromServiceResult(result);
    }

    [HttpPost("out")]
    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.WarehouseKeeper}")]
    public async Task<IActionResult> RecordOut(
        [FromBody] RecordStockOutDto dto,
        CancellationToken ct = default)
    {
        var result = await _stockManagementService.RecordOutAsync(dto, ct);
        return FromServiceResult(result);
    }

    [HttpPost("transfer")]
    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.WarehouseKeeper}")]
    public async Task<IActionResult> RecordTransfer(
        [FromBody] RecordStockTransferDto dto,
        CancellationToken ct = default)
    {
        var result = await _stockManagementService.RecordTransferAsync(dto, ct);
        return FromServiceResult(result);
    }
}
