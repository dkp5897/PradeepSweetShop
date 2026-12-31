using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PradeepSweetShop.Api.Helpers;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Application.Orders;

namespace PradeepSweetShop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController(IOrderService service) : ControllerBase
{
    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> GetOrders(
        [FromQuery] string? status,
        [FromQuery] string? customerName,
        [FromQuery] string? orderNumber,
        [FromQuery] DateTime? dateFrom,
        [FromQuery] DateTime? dateTo,
        [FromQuery] decimal? minAmount,
        [FromQuery] decimal? maxAmount,
        [FromQuery] string? sortBy,
        [FromQuery] string? sortDir,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50) =>
        (await service.GetOrders(new OrderListFilter(
            status, customerName, orderNumber, dateFrom, dateTo,
            minAmount, maxAmount, sortBy, sortDir, page, pageSize))).ToAction(this);

    [HttpGet("track/{orderNumber}")]
    [EnableRateLimiting("tracking")]
    public async Task<IActionResult> TrackOrder(string orderNumber, [FromHeader(Name = "X-Tracking-Token")] string? token) =>
        (await service.TrackOrder(orderNumber, token, User.IsInRole("Admin"))).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpGet("summary")]
    public async Task<IActionResult> Summary() =>
        (await service.Summary()).ToAction(this);

    [HttpPost]
    [Authorize(AuthenticationSchemes = CustomerSecurity.Scheme, Roles = "Customer")]
    [ValidateCustomerCsrf]
    [EnableRateLimiting("orders")]
    public async Task<IActionResult> PlaceOrder(OrderCreateRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? requestKey) =>
        (await service.PlaceOrder(User.Customer().Id, request, requestKey)).ToAction(this, nameof(TrackOrder), "orderNumber");

    [HttpGet("receipt")]
    [Authorize(AuthenticationSchemes = CustomerSecurity.Scheme, Roles = "Customer")]
    [EnableRateLimiting("tracking")]
    public async Task<IActionResult> RecoverReceipt([FromHeader(Name = "X-Checkout-Key")] string? key) =>
        (await service.RecoverReceipt(User.Customer().Id, key)).ToAction(this);

    [HttpGet("mine")]
    [Authorize(AuthenticationSchemes = CustomerSecurity.Scheme, Roles = "Customer")]
    public async Task<IActionResult> MyOrders([FromQuery] int page = 1) =>
        (await service.MyOrders(User.Customer().Id, page)).ToAction(this);

    [HttpGet("mine/{id:int}")]
    [Authorize(AuthenticationSchemes = CustomerSecurity.Scheme, Roles = "Customer")]
    public async Task<IActionResult> MyOrder(int id) =>
        (await service.MyOrder(User.Customer().Id, id)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpPut("{id}/status")]
    public async Task<IActionResult> UpdateOrderStatus(int id, OrderStatusUpdateRequest request) =>
        (await service.UpdateOrderStatus(id, request)).ToAction(this);

}
