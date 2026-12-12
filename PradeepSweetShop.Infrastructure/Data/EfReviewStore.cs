using Microsoft.EntityFrameworkCore;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.Reviews;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
namespace PradeepSweetShop.Infrastructure.Data;
public sealed class EfReviewStore(ApplicationDbContext context) : IReviewStore
{
    public Task<bool> ProductExistsAsync(int id) => context.Products.AnyAsync(p => p.Id == id);
    public async Task<ProductReview?> FindAsync(int id) => await context.ProductReviews.FindAsync(id);
    public void Add(ProductReview review) => context.ProductReviews.Add(review);
    public void Remove(ProductReview review) => context.ProductReviews.Remove(review);
    public async Task<Page<ProductReviewDto>> ApprovedAsync(int productId, int page, int pageSize)
    {
        var query = context.ProductReviews.AsNoTracking().Where(r => r.ProductId == productId && r.IsApproved);
        var total = await query.CountAsync();
        var reviews = await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Skip((Math.Clamp(page, 1, 100000) - 1) * Math.Clamp(pageSize, 1, 50)).Take(Math.Clamp(pageSize, 1, 50))
            .Select(r => new ProductReviewDto
            {
                Id = r.Id,
                ProductId = r.ProductId,
                CustomerName = r.CustomerName,
                Rating = r.Rating,
                Comment = r.Comment,
                CreatedAt = r.CreatedAt
            })
            .ToListAsync();

        return new(reviews, total);
    
    }
    public async Task<Page<AdminReviewDto>> AdminAsync(int page, int pageSize)
    {

        var total = await context.ProductReviews.CountAsync();
        var reviews = await context.ProductReviews.AsNoTracking()
            .Include(r => r.Product)
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Skip((Math.Clamp(page, 1, 100000) - 1) * Math.Clamp(pageSize, 1, 100)).Take(Math.Clamp(pageSize, 1, 100))
            .Select(r => new AdminReviewDto
            {
                Id = r.Id,
                ProductId = r.ProductId,
                ProductName = r.Product != null ? r.Product.Name : "Deleted Product",
                CustomerName = r.CustomerName,
                CustomerEmail = r.CustomerEmail,
                Rating = r.Rating,
                Comment = r.Comment,
                CreatedAt = r.CreatedAt,
                IsApproved = r.IsApproved
            })
            .ToListAsync();

        return new(reviews, total);
    
    }
}
