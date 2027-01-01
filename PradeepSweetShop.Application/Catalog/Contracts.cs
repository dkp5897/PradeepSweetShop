using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Application.Catalog;

public interface ICatalogStore
{
    Task<List<Category>> CategoriesAsync(bool includeInactive);
    Task<Category?> CategoryAsync(int id);
    Task<bool> CategoryNameExistsAsync(string name, int? except = null);
    Task<bool> CategoryHasProductsAsync(int id);
    void Add(Category category);
    void Remove(Category category);
    Task<Page<ProductResponseDto>> ProductsAsync(int? categoryId, string? search, int page, int pageSize);
    Task<List<ProductResponseDto>> AdminProductsAsync();
    Task<Product?> ProductAsync(int id);
    Task<bool> ProductHasOrdersAsync(int id);
    Task<bool> VariantHasOrdersAsync(int id);
    Task<bool> ImageUrlInUseAsync(string url);
    void Add(Product product);
    void Remove(Product product);
    void Remove(ProductPrice variant);
    void Remove(ProductImage image);
}
public interface ICategoryService
{
    Task<AppResult> GetCategories(); Task<AppResult> GetCategoriesForAdmin(); Task<AppResult> GetCategory(int id);
    Task<AppResult> CreateCategory(Category category); Task<AppResult> UpdateCategory(int id, Category category); Task<AppResult> DeleteCategory(int id);
}
public interface IProductService
{
    Task<AppResult> GetProducts(int? categoryId, string? search, int page = 1, int pageSize = 24);
    Task<AppResult> GetProductsForAdmin(); Task<AppResult> GetProduct(int id);
    Task<AppResult> CreateProduct(ProductCreateUpdateRequest request); Task<AppResult> UpdateProduct(int id, ProductCreateUpdateRequest request); Task<AppResult> DeleteProduct(int id);
}
