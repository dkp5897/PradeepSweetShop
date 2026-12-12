using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PradeepSweetShop.Api.Helpers;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Application.Reviews;

namespace PradeepSweetShop.Api.Controllers;

[ApiController]
[Route("api")]
public class ReviewsController(IReviewService service) : ControllerBase
{
    [HttpGet("products/{productId}/reviews")]
    public async Task<IActionResult> GetProductReviews(int productId, [FromQuery] int page = 1, [FromQuery] int pageSize = 10) =>
        (await service.GetProductReviews(productId, page, pageSize)).ToAction(this);

    [HttpPost("products/{productId}/reviews")]
    [EnableRateLimiting("reviews")]
    public async Task<IActionResult> SubmitProductReview(int productId, [FromBody] ReviewCreateRequest request) =>
        (await service.SubmitProductReview(productId, request)).ToAction(this, nameof(GetProductReviews), "productId");

    [Authorize(Roles = "Admin")]
    [HttpGet("reviews/admin")]
    public async Task<IActionResult> GetAllReviewsForAdmin([FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        (await service.GetAllReviewsForAdmin(page, pageSize)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpPut("reviews/{id}/approval")]
    public async Task<IActionResult> SetApproval(int id, ReviewApprovalRequest request) =>
        (await service.SetApproval(id, request)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpDelete("reviews/{id}")]
    public async Task<IActionResult> DeleteReview(int id) =>
        (await service.DeleteReview(id)).ToAction(this);

}
