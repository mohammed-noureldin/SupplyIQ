using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupplyIQ.API.Constants;
using SupplyIQ.API.DTOs.Categories;
using SupplyIQ.API.Services;

namespace SupplyIQ.API.Controllers;

[Route("api/[controller]")]
[Authorize]
public class CategoriesController : ApiControllerBase
{
    private readonly ICategoryService _categoryService;

    public CategoriesController(ICategoryService categoryService)
    {
        _categoryService = categoryService;
    }

    [HttpGet]
    public async Task<IActionResult> GetCategories(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var result = await _categoryService.GetCategoriesAsync(page, pageSize, search, ct);
        return FromServiceResult(result);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetCategoryById(int id, CancellationToken ct = default)
    {
        var result = await _categoryService.GetCategoryByIdAsync(id, ct);
        return FromServiceResult(result);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> CreateCategory(
        [FromBody] CreateCategoryDto dto,
        CancellationToken ct = default)
    {
        var result = await _categoryService.CreateCategoryAsync(dto, ct);
        return CreatedFromServiceResult(result, nameof(GetCategoryById), c => new { id = c.CategoryId });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> UpdateCategory(
        int id,
        [FromBody] UpdateCategoryDto dto,
        CancellationToken ct = default)
    {
        var result = await _categoryService.UpdateCategoryAsync(id, dto, ct);
        return FromServiceResult(result);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Manager)]
    public async Task<IActionResult> DeleteCategory(int id, CancellationToken ct = default)
    {
        var result = await _categoryService.DeleteCategoryAsync(id, ct);
        return FromServiceResult(result);
    }
}
