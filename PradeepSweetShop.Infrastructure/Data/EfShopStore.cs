using Microsoft.EntityFrameworkCore;
using PradeepSweetShop.Application.Shop;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Infrastructure.Data;

public sealed class EfShopStore(ApplicationDbContext db) : IShopStore
{
    public async Task<ShopStatus> GetStatusAsync() =>
        await db.ShopStatuses.AsNoTracking().SingleOrDefaultAsync(s => s.Id == 1)
            ?? new ShopStatus { Id = 1, IsOpen = true };

    public Task<ShopStatus?> FindForUpdateAsync() =>
        db.ShopStatuses.SingleOrDefaultAsync(s => s.Id == 1);

    public void Add(ShopStatus status) => db.ShopStatuses.Add(status);
}
