using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Constants;
using SupplyIQ.API.DTOs.Purchasing;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class SuppliersController : ApiControllerBase
{
    private readonly ISupplierService _supplierService;

    public SuppliersController(ISupplierService supplierService)
    {
        _supplierService = supplierService;
    }

    // ==========================================
    // GET: api/Suppliers
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> GetSuppliers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default)
    {
        var result = await _supplierService.GetSuppliersAsync(
            page,
            pageSize,
            search,
            isActive,
            ct);

        return FromServiceResult(result);
    }

    // ==========================================
    // GET: api/Suppliers/{id}
    // ==========================================

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetSupplierById(
        int id,
        CancellationToken ct = default)
    {
        var result = await _supplierService.GetSupplierByIdAsync(
            id,
            ct);

        return FromServiceResult(result);
    }

    // ==========================================
    // POST: api/Suppliers
    // ==========================================

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.PurchasingOfficer}")]
    public async Task<IActionResult> CreateSupplier(
        [FromBody] CreateSupplierDto dto,
        CancellationToken ct = default)
    {
        var result = await _supplierService.CreateSupplierAsync(
            dto,
            ct);

        return CreatedFromServiceResult(
            result,
            nameof(GetSupplierById),
            s => new { id = s.SupplierId });
    }

    // ==========================================
    // PUT: api/Suppliers/{id}
    // ==========================================

    [HttpPut("{id:int}")]
    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.PurchasingOfficer}")]
    public async Task<IActionResult> UpdateSupplier(
        int id,
        [FromBody] UpdateSupplierDto dto,
        CancellationToken ct = default)
    {
        var result = await _supplierService.UpdateSupplierAsync(
            id,
            dto,
            ct);

        return FromServiceResult(result);
    }

    // ==========================================
    // GET: api/Suppliers/{id}/products
    // ==========================================

    [HttpGet("{id:int}/products")]
    public async Task<IActionResult> GetSupplierProducts(
        int id,
        CancellationToken ct = default)
    {
        var result = await _supplierService.GetSupplierProductsAsync(
            id,
            ct);

        return FromServiceResult(result);
    }

    // ==========================================
    // POST: api/Suppliers/{id}/products
    // ==========================================

    [HttpPost("{id:int}/products")]
    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.PurchasingOfficer}")]
    public async Task<IActionResult> AddSupplierProduct(
        int id,
        [FromBody] SupplierProductDto dto,
        CancellationToken ct = default)
    {
        var result = await _supplierService.AddSupplierProductAsync(
            id,
            dto,
            ct);

        return FromServiceResult(result);
    }

    // ==========================================
    // PUT: api/Suppliers/{id}/products/{productId}
    // ==========================================

    [HttpPut("{id:int}/products/{productId:int}")]
    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.PurchasingOfficer}")]
    public async Task<IActionResult> UpdateSupplierProduct(
        int id,
        int productId,
        [FromBody] SupplierProductDto dto,
        CancellationToken ct = default)
    {
        var result = await _supplierService.UpdateSupplierProductAsync(
            id,
            productId,
            dto,
            ct);

        return FromServiceResult(result);
    }
}