using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Application.Shop;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Domain.Rules;
using static PradeepSweetShop.Application.Common.AppResult;

namespace PradeepSweetShop.Application.Orders;

public sealed class OrderService(IOrderStore store, IOrderQueries queries, IShopStore shopStore, IUnitOfWork unit,
    ITrackingTokens tokens, ShopOptions shop, IOrderNotifications notifications) : IOrderService
{
    public async Task<AppResult> GetOrders(OrderListFilter filter)
    {
        var normalized = filter with
        {
            Status = string.IsNullOrWhiteSpace(filter.Status) ? null : filter.Status.Trim(),
            CustomerName = string.IsNullOrWhiteSpace(filter.CustomerName) ? null : filter.CustomerName.Trim(),
            OrderNumber = string.IsNullOrWhiteSpace(filter.OrderNumber) ? null : filter.OrderNumber.Trim(),
            SortBy = string.IsNullOrWhiteSpace(filter.SortBy) ? "date" : filter.SortBy.Trim().ToLowerInvariant(),
            SortDir = string.Equals(filter.SortDir, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc",
            Page = Math.Clamp(filter.Page, 1, 100000),
            PageSize = Math.Clamp(filter.PageSize, 1, 100)
        };
        var result = await queries.ListAsync(normalized);
        return Ok(result.Items.Select(o => Map(o, true)), result.TotalCount);
    }

    public async Task<AppResult> TrackOrder(string orderNumber, string? token, bool isAdmin)
    {
        // Return the same response for missing, unknown, and unauthorized references.
        if (!isAdmin && !tokens.Validate(orderNumber, token))
            return NotFound(new { message = "Order not found. Check your order reference and private tracking code." });
        var order = await queries.ByNumberAsync(orderNumber);
        if (order is null) return NotFound(new { message = "Order not found." });
        return Ok(Map(order, isAdmin));
    }

    public async Task<AppResult> Summary() => Ok(await queries.SummaryAsync());

    public async Task<AppResult> PlaceOrder(Guid customerId, OrderCreateRequest request,
        string? requestKey)
    {
        if (!Guid.TryParseExact(requestKey, "D", out var parsedKey))
            return BadRequest(new { message = "A valid Idempotency-Key is required. Refresh checkout and try again." });
        requestKey = parsedKey.ToString("D");

        request.OrderNotes = string.IsNullOrWhiteSpace(request.OrderNotes) ? null : request.OrderNotes.Trim();
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { customerId, request }))));


            await using var transaction = await unit.BeginAsync();
            // Serialize retries of a request across API instances, without locking unrelated orders.
            var lockName = "checkout:" + requestKey;
            await unit.LockAsync(lockName);
            var existing = await queries.ByKeyAsync(requestKey);
            if (existing is not null)
            {
                if (existing.CustomerId != customerId) return NotFound();
                if (existing.RequestHash != fingerprint)
                    return Conflict(new { message = "This checkout reference was already used for different details. Start a new order." });
                await transaction.CommitAsync();
                return Ok(Map(existing, false));
            }

            var shopStatus = await shopStore.GetStatusAsync();
            if (!shopStatus.IsOpen)
            {
                var closedMessage = string.IsNullOrWhiteSpace(shopStatus.ClosedMessage)
                    ? "The shop is currently closed for online orders. Please check back during opening hours."
                    : shopStatus.ClosedMessage;
                return Unavailable(new { message = closedMessage });
            }

            await unit.LockAsync("customer:" + customerId);
            if (!await store.HasVerifiedMobileAsync(customerId))
                return Forbidden(new { message = "Please verify a mobile number before placing a Cash on Delivery order.", requiresMobileVerification = true });
            var address = await store.AddressAsync(request.SourceAddressId, customerId);
            if (address is null) return NotFound(new { message = "Saved delivery address not found. Select an address from your account." });
            var customerEmail = await store.EmailAsync(customerId);

            if (!shop.DeliveryPincodes.Contains(address.Pincode))
                return BadRequest(new { message = $"We currently deliver to pincode {string.Join(", ", shop.DeliveryPincodes)}." });

            var ids = request.Items.Select(i => i.ProductPriceId).Distinct().ToArray();
            var variants = await store.VariantsAsync(ids);
            var orderItems = new List<OrderItem>();
            foreach (var group in request.Items.GroupBy(i => new { i.ProductId, i.ProductPriceId }).OrderBy(g => g.Key.ProductPriceId))
            {
                var quantity = group.Sum(i => i.Quantity);
                if (!variants.TryGetValue(group.Key.ProductPriceId, out var variant) ||
                    variant.ProductId != group.Key.ProductId || !variant.IsAvailable ||
                    variant.Product?.IsActive != true || variant.Product.Category?.IsActive != true)
                    return BadRequest(new { message = "An item is no longer available. Please review your cart." });

                // The condition and decrement are one SQL operation. A concurrent
                // buyer must wait and then recheck stock against the committed value.
                var changed = await store.ReserveAsync(variant, quantity);
                if (!changed)
                    return Conflict(new { message = $"Not enough stock for {variant.Product.Name} ({variant.Unit}). Please review your cart." });
                orderItems.Add(new OrderItem
                {
                    ProductId = variant.ProductId,
                    ProductPriceId = variant.Id,
                    Quantity = quantity,
                    UnitPrice = variant.Price,
                    TotalPrice = variant.Price * quantity
                });
            }

            var subtotal = orderItems.Sum(i => i.TotalPrice);
            if (subtotal < shop.MinimumOrder)
                return BadRequest(new { message = $"The minimum order is ₹{shop.MinimumOrder:0.##}, excluding delivery." });
            var deliveryFee = shop.FeeFor(subtotal);
            var total = subtotal + deliveryFee;
            if (request.ExpectedTotal is not null && total != request.ExpectedTotal)
                return Conflict(new { message = "Prices have changed. Refresh your cart and confirm the updated total." });
            var order = new Order
            {
                OrderNumber = $"PSH-{DateTime.UtcNow:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(12))}",
                RequestKey = requestKey,
                RequestHash = fingerprint,
                CustomerId = customerId,
                SourceAddressId = address.Id,
                DeliveryPincode = address.Pincode,
                CustomerName = address.RecipientName,
                CustomerPhone = address.RecipientPhone,
                CustomerEmail = customerEmail,
                DeliveryAddress = address.DeliveryText() + ", Pincode " + address.Pincode,
                OrderNotes = request.OrderNotes,
                TotalAmount = total,
                DeliveryFee = deliveryFee,
                OrderItems = orderItems
            };
            store.Add(order);
            await unit.SaveAsync();
            await transaction.CommitAsync();
            var saved = await queries.GetAsync(order.Id);
            await notifications.NewOrderAsync(Map(saved, true));
            return Created(Map(saved, false), order.OrderNumber);
    }

    // The random checkout key is a private recovery credential. Serialize with
    // submission so a lost response can be resolved before a changed retry.
    public async Task<AppResult> RecoverReceipt(Guid customerId, string? key)
    {
        if (!Guid.TryParseExact(key, "D", out var parsed)) return NotFound();
        await using var transaction = await unit.BeginAsync();
        var lockName = "checkout:" + parsed.ToString("D");
        await unit.LockAsync(lockName);

        var order = await queries.ByKeyAsync(parsed.ToString("D"));
        await transaction.CommitAsync();
        return order is null || order.CustomerId != customerId ? NoContent() : Ok(Map(order, false));
    }

    public async Task<AppResult> MyOrders(Guid customerId, int page = 1)
    {
        var result = await queries.ForCustomerAsync(customerId, Math.Clamp(page, 1, 100000));
        return Ok(result.Items.Select(o => Map(o, true)), result.TotalCount);
    }

    public async Task<AppResult> MyOrder(Guid customerId, int id)
    {

        var order = await queries.OwnedAsync(id, customerId);
        return order is null ? NotFound() : Ok(Map(order, true));
    }

    public async Task<AppResult> UpdateOrderStatus(int id, OrderStatusUpdateRequest request)
    {
        await using var transaction = await unit.BeginAsync();
        var order = await store.ForUpdateAsync(id);
        if (order is null) return NotFound(new { message = "Order not found." });
        if (!OrderTransitions.Allows(order.OrderStatus, request.Status))
            return Conflict(new { message = $"Cannot change {order.OrderStatus} to {request.Status}." });
        if (request.Status == "Cancelled" && order.OrderStatus != "Cancelled")
            foreach (var item in order.OrderItems.OrderBy(i => i.ProductPriceId))
                await store.RestoreAsync(item.ProductPriceId, item.Quantity);
        order.OrderStatus = request.Status;
        order.PaymentStatus = OrderTransitions.PaymentStatus(request.Status);
        await unit.SaveAsync();
        await transaction.CommitAsync();
        await notifications.StatusChangedAsync(order.OrderNumber, order.OrderStatus, order.PaymentStatus);
        return Ok(new { status = order.OrderStatus, paymentStatus = order.PaymentStatus });
    }

    private OrderResponseDto Map(Order order, bool includePersonalDetails) => new()
    {
        Id = order.Id,
        OrderNumber = order.OrderNumber,
        TrackingToken = tokens.Create(order.OrderNumber),
        Subtotal = order.OrderItems.Sum(i => i.TotalPrice),
        DeliveryFee = order.DeliveryFee,
        CustomerName = includePersonalDetails ? order.CustomerName : "",
        CustomerPhone = includePersonalDetails ? order.CustomerPhone : "",
        CustomerEmail = includePersonalDetails ? order.CustomerEmail : null,
        DeliveryAddress = includePersonalDetails ? order.DeliveryAddress : "",
        OrderNotes = includePersonalDetails ? order.OrderNotes : null,
        OrderDate = order.OrderDate,
        OrderStatus = order.OrderStatus,
        TotalAmount = order.TotalAmount,
        PaymentMethod = order.PaymentMethod,
        PaymentStatus = order.PaymentStatus,
        OrderItems = [.. order.OrderItems.Select(i => new OrderItemResponseDto
        {
            Id = i.Id, ProductId = i.ProductId, ProductName = i.Product?.Name,
            ProductPriceId = i.ProductPriceId, UnitName = i.ProductPrice?.Unit,
            Quantity = i.Quantity, UnitPrice = i.UnitPrice, TotalPrice = i.TotalPrice
        })]
    };
}
