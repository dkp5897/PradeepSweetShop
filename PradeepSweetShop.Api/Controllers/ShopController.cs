using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PradeepSweetShop.Api.Helpers;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Application.Shop;

namespace PradeepSweetShop.Api.Controllers;

[ApiController]
[Route("api/shop")]
public class ShopController(IShopService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get() =>
        (await service.GetShopInfo()).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpPut("status")]
    public async Task<IActionResult> UpdateStatus([FromBody] ShopStatusUpdateRequest request) =>
        (await service.UpdateStatus(request)).ToAction(this);
}
