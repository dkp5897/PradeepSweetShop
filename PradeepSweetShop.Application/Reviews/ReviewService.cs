using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using static PradeepSweetShop.Application.Common.AppResult;
namespace PradeepSweetShop.Application.Reviews;
public sealed class ReviewService(IReviewStore store, IUnitOfWork unit) : IReviewService
{
    // GET: api/products/5/reviews (Public - Get approved reviews for a product)
    public async Task<AppResult> GetProductReviews(int productId, int page = 1, int pageSize = 10)
    {
        if (!await store.ProductExistsAsync(productId)) return NotFound(new { message = "Product not found." });
        var result = await store.ApprovedAsync(productId, page, pageSize);
        return Ok(result.Items, result.TotalCount);
    }

    // POST: api/products/5/reviews (Public - Submit a review for a product)
    public async Task<AppResult> SubmitProductReview(int productId, ReviewCreateRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.CustomerName))
        {
            return BadRequest(new { message = "Customer name is required." });
        }

        if (request.Rating < 1 || request.Rating > 5)
        {
            return BadRequest(new { message = "Rating must be between 1 and 5 stars." });
        }

        var productExists = await store.ProductExistsAsync(productId);
        if (!productExists)
        {
            return NotFound(new { message = "Product not found." });
        }

        var review = new ProductReview
        {
            ProductId = productId,
            CustomerName = request.CustomerName.Trim(),
            CustomerEmail = string.IsNullOrWhiteSpace(request.CustomerEmail) ? null : request.CustomerEmail.Trim(),
            Rating = request.Rating,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            CreatedAt = DateTime.UtcNow,
            IsApproved = false
        };

        store.Add(review);
        await unit.SaveAsync();

        var responseDto = new ProductReviewDto
        {
            Id = review.Id,
            ProductId = review.ProductId,
            CustomerName = review.CustomerName,
            Rating = review.Rating,
            Comment = review.Comment,
            CreatedAt = review.CreatedAt
        };

        return Created(new { message = "Your review has been submitted for approval.", review = responseDto }, productId);
    }

    // GET: api/reviews/admin (Admin - Get all reviews across all products)
    public async Task<AppResult> GetAllReviewsForAdmin(int page = 1, int pageSize = 20)
    {
        var result = await store.AdminAsync(page, pageSize);
        return Ok(result.Items, result.TotalCount);
    }

    // DELETE: api/reviews/5 (Admin - Delete a review)
    public async Task<AppResult> SetApproval(int id, ReviewApprovalRequest request)
    {
        var review = await store.FindAsync(id);
        if (review is null) return NotFound(new { message = "Review not found." });
        review.IsApproved = request.IsApproved;
        await unit.SaveAsync();
        return Ok(new { review.Id, review.IsApproved });
    }

    public async Task<AppResult> DeleteReview(int id)
    {
        var review = await store.FindAsync(id);
        if (review == null)
        {
            return NotFound(new { message = "Review not found." });
        }

        store.Remove(review);
        await unit.SaveAsync();

        return Ok(new { message = "Review deleted successfully." });
    }
}
