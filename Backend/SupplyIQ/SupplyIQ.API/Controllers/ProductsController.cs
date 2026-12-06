using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Constants;
using SupplyIQ.API.DTOs.Products;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class ProductsController : ApiControllerBase
{
    private readonly IProductService _productService;

    public ProductsController(IProductService productService)
    {
        _productService = productService;
    }

    [HttpGet]
    public async Task<IActionResult> GetProducts(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] int? categoryId = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default)
    {
        var result = await _productService.GetProductsAsync(page, pageSize, search, categoryId, isActive, ct);
        return FromServiceResult(result);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetProductById(int id, CancellationToken ct = default)
    {
        var result = await _productService.GetProductByIdAsync(id, ct);
        return FromServiceResult(result);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> CreateProduct(
        [FromBody] CreateProductDto dto,
        CancellationToken ct = default)
    {
        var result = await _productService.CreateProductAsync(dto, ct);
        return CreatedFromServiceResult(result, nameof(GetProductById), p => new { id = p.ProductId });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> UpdateProduct(
        int id,
        [FromBody] UpdateProductDto dto,
        CancellationToken ct = default)
    {
        var result = await _productService.UpdateProductAsync(id, dto, ct);
        return FromServiceResult(result);
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> UpdateProductStatus(
        int id,
        [FromBody] UpdateProductStatusDto dto,
        CancellationToken ct = default)
    {
        var result = await _productService.UpdateProductStatusAsync(id, dto, ct);
        return FromServiceResult(result);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> DeleteProduct(int id, CancellationToken ct = default)
    {
        var result = await _productService.DeleteProductAsync(id, ct);
        return FromServiceResult(result);
    }
}
