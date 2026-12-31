using Microsoft.EntityFrameworkCore;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.Orders;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Infrastructure.Data;

public sealed class EfOrderStore(ApplicationDbContext db) : IOrderStore, IOrderQueries
{
    private IQueryable<Order> Items(IQueryable<Order>? query = null) => (query ?? db.Orders).Include(o => o.OrderItems).ThenInclude(i => i.Product).Include(o => o.OrderItems).ThenInclude(i => i.ProductPrice);
    public async Task<Page<Order>> ListAsync(string? status, int page, int pageSize)
    {
        var query = Items().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(o => o.OrderStatus == status);
        return new(await query.OrderByDescending(o => o.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(), await query.CountAsync());
    }
    public Task<Order?> ByNumberAsync(string number) => Items().AsNoTracking().SingleOrDefaultAsync(o => o.OrderNumber == number);
    public async Task<object> SummaryAsync() => new { pending = await db.Orders.CountAsync(o => o.OrderStatus == "Pending"), preparing = await db.Orders.CountAsync(o => o.OrderStatus == "Preparing"), revenue = await db.Orders.Where(o => o.OrderStatus == "Delivered").SumAsync(o => (decimal?)o.TotalAmount) ?? 0, products = await db.Products.CountAsync() };
    public async Task<Page<Order>> ForCustomerAsync(Guid customerId, int page)
    {
        var query = Items().AsNoTracking().Where(o => o.CustomerId == customerId);
        return new(await query.OrderByDescending(o => o.Id).Skip((page - 1) * 20).Take(20).ToListAsync(), await query.CountAsync());
    }
    public Task<Order?> OwnedAsync(int id, Guid customerId) => Items().AsNoTracking().SingleOrDefaultAsync(o => o.Id == id && o.CustomerId == customerId);
    public Task<Order> GetAsync(int id) => Items().AsNoTracking().SingleAsync(o => o.Id == id);
    public Task<Order?> ByKeyAsync(string key) => Items().AsNoTracking().SingleOrDefaultAsync(o => o.RequestKey == key);
    public Task<bool> HasVerifiedMobileAsync(Guid customerId) => db.CustomerContacts.AnyAsync(c => c.CustomerId == customerId && c.ContactType == "Mobile");
    public Task<CustomerAddress?> AddressAsync(Guid? addressId, Guid customerId) => db.CustomerAddresses.AsNoTracking().SingleOrDefaultAsync(a => a.Id == addressId && a.CustomerId == customerId);
    public Task<string?> EmailAsync(Guid customerId) => db.CustomerContacts.Where(c => c.CustomerId == customerId && c.ContactType == "Email" && c.IsPrimary).Select(c => c.NormalizedValue).SingleOrDefaultAsync();
    public Task<Dictionary<int, ProductPrice>> VariantsAsync(int[] ids) => db.ProductPrices.AsNoTracking().Include(p => p.Product).ThenInclude(p => p!.Category).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
    public async Task<bool> ReserveAsync(ProductPrice variant, int quantity) => await db.ProductPrices.Where(p => p.Id == variant.Id && p.IsAvailable && p.Price == variant.Price && p.StockQuantity >= quantity && p.Product!.IsActive && p.Product.Category!.IsActive).ExecuteUpdateAsync(u => u.SetProperty(p => p.StockQuantity, p => p.StockQuantity - quantity)) == 1;
    public void Add(Order order) => db.Orders.Add(order);
    public Task<Order?> ForUpdateAsync(int id) => Items(db.Orders.FromSqlInterpolated($"SELECT * FROM [Orders] WITH (UPDLOCK, ROWLOCK) WHERE [Id]={id}")).SingleOrDefaultAsync();
    public async Task RestoreAsync(int variantId, int quantity) => await db.ProductPrices.Where(p => p.Id == variantId).ExecuteUpdateAsync(u => u.SetProperty(p => p.StockQuantity, p => p.StockQuantity + quantity));
}
