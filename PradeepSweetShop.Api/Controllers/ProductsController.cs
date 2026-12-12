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
public class ProductsController(IProductService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetProducts([FromQuery] int? categoryId, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 24) =>
        (await service.GetProducts(categoryId, search, page, pageSize)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<IActionResult> GetProductsForAdmin() =>
        (await service.GetProductsForAdmin()).ToAction(this);

    [HttpGet("{id}")]
    public async Task<IActionResult> GetProduct(int id) =>
        (await service.GetProduct(id)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<IActionResult> CreateProduct([FromBody] ProductCreateUpdateRequest request) =>
        (await service.CreateProduct(request)).ToAction(this, nameof(GetProduct));

    [Authorize(Roles = "Admin")]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateProduct(int id, [FromBody] ProductCreateUpdateRequest request) =>
        (await service.UpdateProduct(id, request)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteProduct(int id) =>
        (await service.DeleteProduct(id)).ToAction(this);

}
