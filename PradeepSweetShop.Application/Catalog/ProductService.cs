using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using static PradeepSweetShop.Application.Common.AppResult;
namespace PradeepSweetShop.Application.Catalog;
public sealed class ProductService(ICatalogStore store, IUnitOfWork unit, IProductImageStorage imageStorage) : IProductService
{
    // GET: api/products (Public - Active products and active price variants)
    public async Task<AppResult> GetProducts(int? categoryId, string? search, int page = 1, int pageSize = 24)
    {
        var result = await store.ProductsAsync(categoryId, search, page, pageSize);
        return Ok(result.Items, result.TotalCount);
    }

    // GET: api/products/admin (Admin - All products and variants)
    public async Task<AppResult> GetProductsForAdmin()
    {
        return Ok(await store.AdminProductsAsync());
    }

    // GET: api/products/5
    public async Task<AppResult> GetProduct(int id)
    {
        var product = await store.ProductAsync(id);

        if (product == null || !product.IsActive || product.Category?.IsActive != true)
        {
            return NotFound(new { message = "Product not found." });
        }

        var approvedReviews = product.Reviews.Where(r => r.IsApproved).ToList();
        var dto = new ProductResponseDto
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            CategoryId = product.CategoryId,
            CategoryName = product.Category?.Name,
            ImageUrl = product.ImageUrl,
            IsActive = product.IsActive,
            AverageRating = approvedReviews.Any() ? Math.Round(approvedReviews.Average(r => (double)r.Rating), 1) : 0,
            ReviewCount = approvedReviews.Count,
            Prices = [.. product.Prices.Select(pr => new ProductPriceDto
            {
                Id = pr.Id,
                Unit = pr.Unit,
                Price = pr.Price,
                StockQuantity = pr.StockQuantity,
                IsAvailable = pr.IsAvailable
            })],
            Images = [.. product.Images
                .OrderBy(i => i.SortOrder)
                .ThenBy(i => i.Id)
                .Select(i => new ProductImageDto { Id = i.Id, Url = i.Url, SortOrder = i.SortOrder })]
        };

        return Ok(dto);
    }

    // POST: api/products (Admin only)
    public async Task<AppResult> CreateProduct(ProductCreateUpdateRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new { message = "Product name is required." });
        }

        if (request.Prices == null || request.Prices.Count == 0)
        {
            return BadRequest(new { message = "At least one pricing option/variant is required." });
        }

        var categoryExists = await store.CategoryAsync(request.CategoryId) is not null;
        if (!categoryExists)
        {
            return BadRequest(new { message = "Invalid category." });
        }

        var normalizedImages = NormalizeImages(request);
        var product = new Product
        {
            Name = request.Name,
            Description = request.Description,
            CategoryId = request.CategoryId,
            ImageUrl = normalizedImages.FirstOrDefault(),
            IsActive = request.IsActive,
            Prices = [.. request.Prices.Select(p => new ProductPrice
            {
                Unit = p.Unit,
                Price = p.Price,
                StockQuantity = p.StockQuantity,
                IsAvailable = p.IsAvailable
            })],
            Images = [.. normalizedImages.Select((url, index) => new ProductImage
            {
                Url = url,
                SortOrder = index
            })]
        };

        store.Add(product);
        await unit.SaveAsync();

        return Created(product, product.Id);
    }

    // PUT: api/products/5 (Admin only)
    public async Task<AppResult> UpdateProduct(int id, ProductCreateUpdateRequest request)
    {
        if (request == null || string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest(new { message = "Product name is required." });
        }

        if (request.Prices == null || request.Prices.Count == 0)
        {
            return BadRequest(new { message = "At least one pricing option/variant is required." });
        }

        var product = await store.ProductAsync(id);

        if (product == null)
        {
            return NotFound(new { message = "Product not found." });
        }

        var categoryExists = await store.CategoryAsync(request.CategoryId) is not null;
        if (!categoryExists)
        {
            return BadRequest(new { message = "Invalid category." });
        }

        // Update product details
        if (request.Prices.Where(p => p.Id != 0).Any(p =>
            product.Prices.All(existing => existing.Id != p.Id) ||
            product.Prices.Any(existing => existing.Id == p.Id && p.OriginalStockQuantity != existing.StockQuantity)))
            return Conflict(new { message = "Stock changed while you were editing. Reopen this product to load the current stock." });
        if (request.Prices.Where(p => p.Id != 0).GroupBy(p => p.Id).Any(g => g.Count() > 1))
            return BadRequest(new { message = "Duplicate pack sizes are not allowed." });
        var normalizedImages = NormalizeImages(request);
        var removedUrls = product.Images
            .Select(i => i.Url)
            .Where(url => !normalizedImages.Contains(url, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        product.Name = request.Name;
        product.Description = request.Description;
        product.CategoryId = request.CategoryId;
        product.ImageUrl = normalizedImages.FirstOrDefault();
        product.IsActive = request.IsActive;

        // Replace product gallery ordering while preserving existing rows where URLs match.
        foreach (var existing in product.Images.ToList())
        {
            store.Remove(existing);
        }
        for (var i = 0; i < normalizedImages.Count; i++)
        {
            product.Images.Add(new ProductImage { Url = normalizedImages[i], SortOrder = i });
        }

        // Manage price variants:
        // Identify deleted variants (those in database but not in request)
        var requestPriceIds = request.Prices.Select(p => p.Id).ToList();
        var deletedPrices = product.Prices.Where(p => !requestPriceIds.Contains(p.Id)).ToList();
        
        foreach (var dp in deletedPrices)
        {
            // If the price variant has orders, we shouldn't hard-delete it, just deactivate it
            var hasOrders = await store.VariantHasOrdersAsync(dp.Id);
            if (hasOrders)
            {
                dp.IsAvailable = false;
            }
            else
            {
                store.Remove(dp);
            }
        }

        // Add or update variants from request
        foreach (var rp in request.Prices)
        {
            if (rp.Id == 0) // New variant
            {
                product.Prices.Add(new ProductPrice
                {
                    Unit = rp.Unit,
                    Price = rp.Price,
                    StockQuantity = rp.StockQuantity,
                    IsAvailable = rp.IsAvailable
                });
            }
            else // Existing variant
            {
                var ep = product.Prices.FirstOrDefault(p => p.Id == rp.Id);
                if (ep != null)
                {
                    ep.Unit = rp.Unit;
                    ep.Price = rp.Price;
                    ep.StockQuantity = rp.StockQuantity;
                    ep.IsAvailable = rp.IsAvailable;
                }
            }
        }

        await unit.SaveAsync();
        await DeleteUnusedImagesAsync(removedUrls);
        return Ok(new { message = "Product updated successfully." });
    }

    // DELETE: api/products/5 (Admin only - soft deactivates or deletes if no order history)
    public async Task<AppResult> DeleteProduct(int id)
    {
        var product = await store.ProductAsync(id);
        if (product == null)
        {
            return NotFound(new { message = "Product not found." });
        }

        // Check if there are order items referencing this product
        var hasOrders = await store.ProductHasOrdersAsync(id);
        if (hasOrders)
        {
            // Soft delete by deactivating
            product.IsActive = false;
            await unit.SaveAsync();
            return Ok(new { message = "Product has order history. Deactivated instead of deleted.", deactivated = true });
        }

        var removedUrls = product.Images
            .Select(i => i.Url)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        store.Remove(product);
        await unit.SaveAsync();
        await DeleteUnusedImagesAsync(removedUrls);
        return Ok(new { message = "Product deleted successfully.", deleted = true });
    }

    private async Task DeleteUnusedImagesAsync(IEnumerable<string> urls)
    {
        foreach (var url in urls)
        {
            if (!await store.ImageUrlInUseAsync(url))
            {
                await imageStorage.DeleteAsync(url);
            }
        }
    }

    private static List<string> NormalizeImages(ProductCreateUpdateRequest request) =>
        (request.ImageUrls ?? [])
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Select(url => url.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();
}
