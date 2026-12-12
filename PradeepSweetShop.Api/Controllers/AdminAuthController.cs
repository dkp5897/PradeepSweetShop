using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PradeepSweetShop.Api.Helpers;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Application.Security;
using System.Security.Claims;

namespace PradeepSweetShop.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AdminAuthController(IAdminAuthService service) : ControllerBase
{
    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] AdminLoginRequest request) =>
        (await service.Login(request)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [EnableRateLimiting("login")]
    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword(AdminPasswordRequest request) =>
        (await service.ChangePassword(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0, request)).ToAction(this);

}
