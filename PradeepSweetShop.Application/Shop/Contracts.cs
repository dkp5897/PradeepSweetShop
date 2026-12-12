using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Application.Shop;

public interface IShopStore
{
    Task<ShopStatus> GetStatusAsync();
    Task<ShopStatus?> FindForUpdateAsync();
    void Add(ShopStatus status);
}

public interface IShopService
{
    Task<AppResult> GetShopInfo();
    Task<AppResult> UpdateStatus(ShopStatusUpdateRequest request);
}
