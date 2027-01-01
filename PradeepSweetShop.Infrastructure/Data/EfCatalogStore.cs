using Microsoft.EntityFrameworkCore;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.Catalog;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
namespace PradeepSweetShop.Infrastructure.Data;
public sealed class EfCatalogStore(ApplicationDbContext context) : ICatalogStore
{
    public Task<List<Category>> CategoriesAsync(bool includeInactive) => context.Categories.Where(c => includeInactive || c.IsActive).OrderBy(c => c.Name).ToListAsync();
    public async Task<Category?> CategoryAsync(int id) => await context.Categories.FindAsync(id);
    public Task<bool> CategoryNameExistsAsync(string name, int? except = null) => context.Categories.AnyAsync(c => (except == null || c.Id != except) && c.Name.ToLower() == name.ToLower());
    public Task<bool> CategoryHasProductsAsync(int id) => context.Products.AnyAsync(p => p.CategoryId == id);
    public void Add(Category category) => context.Categories.Add(category);
    public void Remove(Category category) => context.Categories.Remove(category);
    public Task<Product?> ProductAsync(int id) => context.Products
        .Include(p => p.Prices)
        .Include(p => p.Category)
        .Include(p => p.Reviews)
        .Include(p => p.Images)
        .FirstOrDefaultAsync(p => p.Id == id);
    public Task<bool> ProductHasOrdersAsync(int id) => context.OrderItems.AnyAsync(o => o.ProductId == id);
    public Task<bool> VariantHasOrdersAsync(int id) => context.OrderItems.AnyAsync(o => o.ProductPriceId == id);
    public Task<bool> ImageUrlInUseAsync(string url) => context.ProductImages.AnyAsync(i => i.Url == url);
    public void Add(Product product) => context.Products.Add(product);
    public void Remove(Product product) => context.Products.Remove(product);
    public void Remove(ProductPrice variant) => context.ProductPrices.Remove(variant);
    public void Remove(ProductImage image) => context.ProductImages.Remove(image);
    public async Task<Page<ProductResponseDto>> ProductsAsync(int? categoryId, string? search, int page, int pageSize)
    {

        var query = context.Products
            .Include(p => p.Category)
            .Include(p => p.Prices)
            .Where(p => p.IsActive && p.Category!.IsActive)
            .AsQueryable();

        if (categoryId.HasValue)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            query = query.Where(p => p.Name.Contains(search) ||
                                     (p.Description != null && p.Description.Contains(search)));
        }

        page = Math.Clamp(page, 1, 100000);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await query.CountAsync();
        var products = await query.AsNoTracking()
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new ProductResponseDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                CategoryId = p.CategoryId,
                CategoryName = p.Category!.Name,
                ImageUrl = p.ImageUrl,
                IsActive = p.IsActive,
                AverageRating = p.Reviews.Any(r => r.IsApproved)
                    ? Math.Round(p.Reviews.Where(r => r.IsApproved).Average(r => (double)r.Rating), 1)
                    : 0,
                ReviewCount = p.Reviews.Count(r => r.IsApproved),
                Prices = p.Prices
                    .Where(pr => pr.IsAvailable)
                    .Select(pr => new ProductPriceDto
                    {
                        Id = pr.Id,
                        Unit = pr.Unit,
                        Price = pr.Price,
                        StockQuantity = pr.StockQuantity,
                        IsAvailable = pr.IsAvailable
                    }).ToList(),
                Images = p.Images
                    .OrderBy(i => i.SortOrder)
                    .ThenBy(i => i.Id)
                    .Select(i => new ProductImageDto
                    {
                        Id = i.Id,
                        Url = i.Url,
                        SortOrder = i.SortOrder
                    }).ToList()
            })
            .ToListAsync();

        return new(products, total);
    
    }
    public async Task<List<ProductResponseDto>> AdminProductsAsync()
    {

        var products = await context.Products
            .Include(p => p.Category)
            .Include(p => p.Prices)
            .OrderBy(p => p.Name)
            .Select(p => new ProductResponseDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                CategoryId = p.CategoryId,
                CategoryName = p.Category!.Name,
                ImageUrl = p.ImageUrl,
                IsActive = p.IsActive,
                AverageRating = p.Reviews.Any(r => r.IsApproved)
                    ? Math.Round(p.Reviews.Where(r => r.IsApproved).Average(r => (double)r.Rating), 1)
                    : 0,
                ReviewCount = p.Reviews.Count(r => r.IsApproved),
                Prices = p.Prices.Select(pr => new ProductPriceDto
                {
                    Id = pr.Id,
                    Unit = pr.Unit,
                    Price = pr.Price,
                    StockQuantity = pr.StockQuantity,
                    IsAvailable = pr.IsAvailable
                }).ToList(),
                Images = p.Images
                    .OrderBy(i => i.SortOrder)
                    .ThenBy(i => i.Id)
                    .Select(i => new ProductImageDto
                    {
                        Id = i.Id,
                        Url = i.Url,
                        SortOrder = i.SortOrder
                    }).ToList()
            })
            .ToListAsync();

        return products;
    
    }
}
