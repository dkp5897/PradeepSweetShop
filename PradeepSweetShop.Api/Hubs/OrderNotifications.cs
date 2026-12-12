using Microsoft.AspNetCore.SignalR;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Application.Orders;
using PradeepSweetShop.Application.Security;
namespace PradeepSweetShop.Api.Hubs;

public sealed class OrderNotifications(IHubContext<OrderHub> hub, IAdminStore admins,
    IAdminTokens tokens, ILogger<OrderNotifications> logger) : IOrderNotifications
{
    public async Task NewOrderAsync(OrderResponseDto order)
    {
        try
        {
            foreach (var admin in await admins.AdministratorsAsync())
                await hub.Clients.Group($"Admins:{admin.Id}:{tokens.Version(admin.PasswordHash)}").SendAsync("NewOrderReceived", order);
        }
        catch (Exception ex) { logger.LogWarning(ex, "Admin notifications failed; the order was saved."); }
    }
    public async Task StatusChangedAsync(string number, string status, string paymentStatus)
    {
        try { await hub.Clients.Group(number).SendAsync("OrderStatusUpdated", new { orderNumber = number, status, paymentStatus }); }
        catch (Exception ex) { logger.LogWarning(ex, "Live notification failed; the saved order remains available."); }
    }
}
