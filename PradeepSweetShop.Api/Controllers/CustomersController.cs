using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PradeepSweetShop.Api.Helpers;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Application.Customers;
using Microsoft.AspNetCore.Antiforgery;

namespace PradeepSweetShop.Api.Controllers;

[ApiController, Route("api/customer")]
[Authorize(AuthenticationSchemes = CustomerSecurity.Scheme, Roles = "Customer")]
[ValidateCustomerCsrf]
public class CustomersController(ICustomerVerificationService verification, ICustomerProfileService profile, ICustomerAddressService addresses, ICustomerSessionService sessions, IAntiforgery antiforgery) : ControllerBase
{
    [AllowAnonymous, HttpGet("csrf")]
    public IActionResult Csrf() => Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [AllowAnonymous, HttpPost("challenges"), EnableRateLimiting("customer-send")]
    public async Task<IActionResult> LoginChallenge(ChallengeRequest request) =>
        (await verification.RequestChallenge(User.Customer(), request, false, HttpContext.RequestAborted)).ToAction(this);

    [HttpPost("contacts/challenges"), EnableRateLimiting("customer-send")]
    public async Task<IActionResult> ContactChallenge(ChallengeRequest request) =>
        (await verification.RequestChallenge(User.Customer(), request, true, HttpContext.RequestAborted)).ToAction(this);

    [AllowAnonymous, HttpPost("verify"), EnableRateLimiting("customer-verify")]
    public async Task<IActionResult> Verify(VerifyChallengeRequest request) =>
        (await verification.Verify(User.Customer(), request, HttpContext.RequestAborted)).ToAction(this);

    [HttpGet("me")]
    public async Task<IActionResult> Me() =>
        (await profile.Me(User.Customer())).ToAction(this);

    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe(CustomerProfileRequest request) =>
        (await profile.UpdateMe(User.Customer(), request)).ToAction(this);

    [HttpDelete("contacts/{id:guid}")]
    public async Task<IActionResult> RemoveContact(Guid id) =>
        (await profile.RemoveContact(User.Customer(), id)).ToAction(this);

    [HttpGet("addresses")]
    public async Task<IActionResult> Addresses() =>
        (await addresses.Addresses(User.Customer())).ToAction(this);

    [HttpPost("addresses")]
    public async Task<IActionResult> AddAddress(CustomerAddressRequest request) =>
        (await addresses.AddAddress(User.Customer(), request)).ToAction(this);

    [HttpPut("addresses/{id:guid}")]
    public async Task<IActionResult> UpdateAddress(Guid id, CustomerAddressRequest request) =>
        (await addresses.UpdateAddress(User.Customer(), id, request)).ToAction(this);

    [HttpDelete("addresses/{id:guid}")]
    public async Task<IActionResult> DeleteAddress(Guid id) =>
        (await addresses.DeleteAddress(User.Customer(), id)).ToAction(this);

    [HttpPost("logout")]
    public async Task<IActionResult> Logout() =>
        (await sessions.Logout(User.Customer())).ToAction(this);

    [HttpPost("logout-all")]
    public async Task<IActionResult> LogoutAll() =>
        (await sessions.LogoutAll(User.Customer())).ToAction(this);

}
