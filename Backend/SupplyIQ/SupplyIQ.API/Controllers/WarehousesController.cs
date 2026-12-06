using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Constants;
using SupplyIQ.API.DTOs.Warehouses;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class WarehousesController : ApiControllerBase
{
    private readonly IWarehouseService _warehouseService;

    public WarehousesController(IWarehouseService warehouseService)
    {
        _warehouseService = warehouseService;
    }

    [HttpGet]
    public async Task<IActionResult> GetWarehouses(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default)
    {
        var result = await _warehouseService.GetWarehousesAsync(page, pageSize, search, isActive, ct);
        return FromServiceResult(result);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetWarehouseById(int id, CancellationToken ct = default)
    {
        var result = await _warehouseService.GetWarehouseByIdAsync(id, ct);
        return FromServiceResult(result);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> CreateWarehouse(
        [FromBody] CreateWarehouseDto dto,
        CancellationToken ct = default)
    {
        var result = await _warehouseService.CreateWarehouseAsync(dto, ct);
        return CreatedFromServiceResult(result, nameof(GetWarehouseById), w => new { id = w.WarehouseId });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> UpdateWarehouse(
        int id,
        [FromBody] UpdateWarehouseDto dto,
        CancellationToken ct = default)
    {
        var result = await _warehouseService.UpdateWarehouseAsync(id, dto, ct);
        return FromServiceResult(result);
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> UpdateWarehouseStatus(
        int id,
        [FromBody] UpdateWarehouseStatusDto dto,
        CancellationToken ct = default)
    {
        var result = await _warehouseService.UpdateWarehouseStatusAsync(id, dto, ct);
        return FromServiceResult(result);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> DeleteWarehouse(int id, CancellationToken ct = default)
    {
        var result = await _warehouseService.DeleteWarehouseAsync(id, ct);
        return FromServiceResult(result);
    }
}
