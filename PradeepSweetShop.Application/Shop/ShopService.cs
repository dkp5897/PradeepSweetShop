using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using static PradeepSweetShop.Application.Common.AppResult;

namespace PradeepSweetShop.Application.Shop;

public sealed class ShopService(IShopStore store, IUnitOfWork unit, ShopOptions shop, TimeProvider clock) : IShopService
{
    public async Task<AppResult> GetShopInfo()
    {
        var status = await store.GetStatusAsync();
        return Ok(Map(status));
    }

    public async Task<AppResult> UpdateStatus(ShopStatusUpdateRequest request)
    {
        var message = request.IsOpen || string.IsNullOrWhiteSpace(request.ClosedMessage)
            ? null
            : request.ClosedMessage.Trim();
        var now = clock.GetUtcNow().UtcDateTime;

        await using var transaction = await unit.BeginAsync();
        await unit.LockAsync("shop:status");
        var current = await store.FindForUpdateAsync();
        if (current is null)
        {
            current = new ShopStatus { Id = 1, IsOpen = request.IsOpen, ClosedMessage = message, UpdatedAtUtc = now };
            store.Add(current);
        }
        else
        {
            current.IsOpen = request.IsOpen;
            current.ClosedMessage = message;
            current.UpdatedAtUtc = now;
        }
        await unit.SaveAsync();
        await transaction.CommitAsync();
        return Ok(Map(current));
    }

    private ShopInfoResponse Map(ShopStatus status) => new()
    {
        Phone = shop.Phone,
        Address = shop.Address,
        OpeningHours = shop.OpeningHours,
        DeliveryPincodes = shop.DeliveryPincodes,
        MinimumOrder = shop.MinimumOrder,
        DeliveryFee = shop.DeliveryFee,
        FreeDeliveryFrom = shop.FreeDeliveryFrom,
        EstimatedDeliveryMinutes = shop.EstimatedDeliveryMinutes,
        IsOpen = status.IsOpen,
        ClosedMessage = status.IsOpen ? null : status.ClosedMessage,
        StatusUpdatedAtUtc = status.UpdatedAtUtc
    };
}
