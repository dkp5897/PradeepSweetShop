using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using static PradeepSweetShop.Application.Common.AppResult;
namespace PradeepSweetShop.Application.Catalog;
public sealed class CategoryService(ICatalogStore store, IUnitOfWork unit) : ICategoryService
{
    // GET: api/categories (Public - only active categories)
    public async Task<AppResult> GetCategories()
    {
        var categories = await store.CategoriesAsync(false);
        return Ok(categories);
    }

    // GET: api/categories/admin (Admin - all categories)
    public async Task<AppResult> GetCategoriesForAdmin()
    {
        var categories = await store.CategoriesAsync(true);
        return Ok(categories);
    }

    // GET: api/categories/5
    public async Task<AppResult> GetCategory(int id)
    {
        var category = await store.CategoryAsync(id);
        if (category == null)
        {
            return NotFound(new { message = "Category not found." });
        }
        return Ok(category);
    }

    // POST: api/categories (Admin only)
    public async Task<AppResult> CreateCategory(Category category)
    {
        if (category == null || string.IsNullOrWhiteSpace(category.Name))
        {
            return BadRequest(new { message = "Category name is required." });
        }

        var exists = await store.CategoryNameExistsAsync(category.Name);
        if (exists)
        {
            return BadRequest(new { message = "Category with this name already exists." });
        }

        store.Add(category);
        await unit.SaveAsync();

        return Created(category, category.Id);
    }

    // PUT: api/categories/5 (Admin only)
    public async Task<AppResult> UpdateCategory(int id, Category category)
    {
        if (id != category.Id)
        {
            return BadRequest(new { message = "ID mismatch." });
        }

        if (string.IsNullOrWhiteSpace(category.Name))
        {
            return BadRequest(new { message = "Category name is required." });
        }

        var dbCategory = await store.CategoryAsync(id);
        if (dbCategory == null)
        {
            return NotFound(new { message = "Category not found." });
        }

        var exists = await store.CategoryNameExistsAsync(category.Name, id);
        if (exists)
        {
            return BadRequest(new { message = "Another category with this name already exists." });
        }

        dbCategory.Name = category.Name;
        dbCategory.Description = category.Description;
        dbCategory.IsActive = category.IsActive;

        await unit.SaveAsync();
        return Ok(dbCategory);
    }

    // DELETE: api/categories/5 (Admin only - soft deactivates or deletes if no products)
    public async Task<AppResult> DeleteCategory(int id)
    {
        var category = await store.CategoryAsync(id);
        if (category == null)
        {
            return NotFound(new { message = "Category not found." });
        }

        // Check if there are products in this category
        var hasProducts = await store.CategoryHasProductsAsync(id);
        if (hasProducts)
        {
            // If it has products, soft-delete by deactivating it
            category.IsActive = false;
            await unit.SaveAsync();
            return Ok(new { message = "Category has products. Deactivated instead of deleted.", deactivated = true });
        }

        store.Remove(category);
        await unit.SaveAsync();
        return Ok(new { message = "Category deleted successfully.", deleted = true });
    }
}
