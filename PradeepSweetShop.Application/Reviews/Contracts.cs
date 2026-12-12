using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Application.Reviews;

public interface IReviewStore
{
    Task<bool> ProductExistsAsync(int id);
    Task<Page<ProductReviewDto>> ApprovedAsync(int productId, int page, int pageSize);
    Task<Page<AdminReviewDto>> AdminAsync(int page, int pageSize);
    Task<ProductReview?> FindAsync(int id);
    void Add(ProductReview review);
    void Remove(ProductReview review);
}
public interface IReviewService
{
    Task<AppResult> GetProductReviews(int productId, int page = 1, int pageSize = 10);
    Task<AppResult> SubmitProductReview(int productId, ReviewCreateRequest request);
    Task<AppResult> GetAllReviewsForAdmin(int page = 1, int pageSize = 20);
    Task<AppResult> SetApproval(int id, ReviewApprovalRequest request);
    Task<AppResult> DeleteReview(int id);
}
