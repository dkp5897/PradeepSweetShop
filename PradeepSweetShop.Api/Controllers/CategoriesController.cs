using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PradeepSweetShop.Api.Helpers;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Application.Catalog;

namespace PradeepSweetShop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController(ICategoryService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetCategories() =>
        (await service.GetCategories()).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<IActionResult> GetCategoriesForAdmin() =>
        (await service.GetCategoriesForAdmin()).ToAction(this);

    [HttpGet("{id}")]
    public async Task<IActionResult> GetCategory(int id) =>
        (await service.GetCategory(id)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<IActionResult> CreateCategory([FromBody] Category category) =>
        (await service.CreateCategory(category)).ToAction(this, nameof(GetCategory));

    [Authorize(Roles = "Admin")]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCategory(int id, [FromBody] Category category) =>
        (await service.UpdateCategory(id, category)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteCategory(int id) =>
        (await service.DeleteCategory(id)).ToAction(this);

}
