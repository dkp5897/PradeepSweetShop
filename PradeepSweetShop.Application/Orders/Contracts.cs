using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Application.Orders;

public sealed record OrderListFilter(
    string? Status = null,
    string? CustomerName = null,
    string? OrderNumber = null,
    DateTime? DateFrom = null,
    DateTime? DateTo = null,
    decimal? MinAmount = null,
    decimal? MaxAmount = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 50);

public interface IOrderQueries
{
    Task<Page<Order>> ListAsync(OrderListFilter filter);
    Task<Order?> ByNumberAsync(string number);
    Task<object> SummaryAsync();
    Task<Page<Order>> ForCustomerAsync(Guid customerId, int page);
    Task<Order?> OwnedAsync(int id, Guid customerId);
    Task<Order> GetAsync(int id);
    Task<Order?> ByKeyAsync(string key);
}
public interface IOrderStore
{
    Task<bool> HasVerifiedMobileAsync(Guid customerId);
    Task<CustomerAddress?> AddressAsync(Guid? addressId, Guid customerId);
    Task<string?> EmailAsync(Guid customerId);
    Task<Dictionary<int, ProductPrice>> VariantsAsync(int[] ids);
    Task<bool> ReserveAsync(ProductPrice variant, int quantity);
    void Add(Order order);
    Task<Order?> ForUpdateAsync(int id);
    Task RestoreAsync(int variantId, int quantity);
}
public interface IOrderNotifications
{
    Task NewOrderAsync(OrderResponseDto order);
    Task StatusChangedAsync(string number, string status, string paymentStatus);
}
public interface IOrderService
{
    Task<AppResult> GetOrders(OrderListFilter filter);
    Task<AppResult> TrackOrder(string number, string? token, bool isAdmin);
    Task<AppResult> Summary();
    Task<AppResult> PlaceOrder(Guid customerId, OrderCreateRequest request, string? requestKey);
    Task<AppResult> RecoverReceipt(Guid customerId, string? key);
    Task<AppResult> MyOrders(Guid customerId, int page = 1);
    Task<AppResult> MyOrder(Guid customerId, int id);
    Task<AppResult> UpdateOrderStatus(int id, OrderStatusUpdateRequest request);
}
