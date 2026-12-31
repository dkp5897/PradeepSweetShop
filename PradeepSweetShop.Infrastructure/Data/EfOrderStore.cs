using Microsoft.EntityFrameworkCore;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.Orders;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Infrastructure.Data;

public sealed class EfOrderStore(ApplicationDbContext db) : IOrderStore, IOrderQueries
{
    private IQueryable<Order> Items(IQueryable<Order>? query = null) => (query ?? db.Orders).Include(o => o.OrderItems).ThenInclude(i => i.Product).Include(o => o.OrderItems).ThenInclude(i => i.ProductPrice);
    public async Task<Page<Order>> ListAsync(OrderListFilter filter)
    {
        var query = Items().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter.Status))
            query = query.Where(o => o.OrderStatus == filter.Status);
        if (!string.IsNullOrWhiteSpace(filter.CustomerName))
            query = query.Where(o => o.CustomerName.Contains(filter.CustomerName) || o.CustomerPhone.Contains(filter.CustomerName));
        if (!string.IsNullOrWhiteSpace(filter.OrderNumber))
            query = query.Where(o => o.OrderNumber.Contains(filter.OrderNumber));
        if (filter.DateFrom is { } dateFrom)
            query = query.Where(o => o.OrderDate >= dateFrom);
        if (filter.DateTo is { } dateTo)
            query = dateTo.TimeOfDay == TimeSpan.Zero
                ? query.Where(o => o.OrderDate < dateTo.AddDays(1))
                : query.Where(o => o.OrderDate <= dateTo);
        if (filter.MinAmount is { } minAmount)
            query = query.Where(o => o.TotalAmount >= minAmount);
        if (filter.MaxAmount is { } maxAmount)
            query = query.Where(o => o.TotalAmount <= maxAmount);

        var asc = string.Equals(filter.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        var ordered = filter.SortBy switch
        {
            "amount" => asc ? query.OrderBy(o => o.TotalAmount).ThenBy(o => o.Id) : query.OrderByDescending(o => o.TotalAmount).ThenByDescending(o => o.Id),
            "customer" => asc ? query.OrderBy(o => o.CustomerName).ThenBy(o => o.Id) : query.OrderByDescending(o => o.CustomerName).ThenByDescending(o => o.Id),
            "status" => asc ? query.OrderBy(o => o.OrderStatus).ThenBy(o => o.Id) : query.OrderByDescending(o => o.OrderStatus).ThenByDescending(o => o.Id),
            "ref" => asc ? query.OrderBy(o => o.OrderNumber).ThenBy(o => o.Id) : query.OrderByDescending(o => o.OrderNumber).ThenByDescending(o => o.Id),
            _ => asc ? query.OrderBy(o => o.OrderDate).ThenBy(o => o.Id) : query.OrderByDescending(o => o.OrderDate).ThenByDescending(o => o.Id)
        };

        return new(
            await ordered.Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(),
            await query.CountAsync());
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
