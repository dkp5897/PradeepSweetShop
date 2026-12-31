using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.Customers;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Application.Orders;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Application.Shop;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Domain.Rules;

// These tests reference only Application/Domain: no HTTP server, EF, SQL,
// provider credentials or mocking framework is required.
var passed = 0;
void Check(bool value, string description)
{
    if (!value) throw new Exception("FAIL: " + description);
    Console.WriteLine("PASS: " + description); passed++;
}
var actor = new CustomerActor(Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow);
var store = new AddressStore();
var unit = new TestUnit();
var addresses = new CustomerAddressService(store, unit, TimeProvider.System);
CustomerAddressRequest Request(string? version = null) => new()
{
    RecipientName = "Test Customer", RecipientPhone = "9876543210", AddressLine1 = "Test street 123",
    City = "Chakiya", State = "Uttar Pradesh", Pincode = "232103", RowVersion = version
};
var foreign = new CustomerAddress { CustomerId = Guid.NewGuid(), RowVersion = [1, 2] };
store.Items.Add(foreign);
Check((await addresses.DeleteAddress(actor, foreign.Id)).Outcome == Outcome.Missing && store.Items.Contains(foreign),
    "Address service refuses to delete another customer's address");
Check((await addresses.UpdateAddress(actor, foreign.Id, Request())).Outcome == Outcome.Missing,
    "Address service refuses to update another customer's address");
var own = new CustomerAddress { CustomerId = actor.Id, RowVersion = [3, 4], IsDefault = true };
store.Items.Add(own);
Check((await addresses.UpdateAddress(actor, own.Id, Request("stale"))).Outcome == Outcome.Conflict && unit.Saves == 0,
    "Stale version is rejected by the service without saving");
Check((await addresses.UpdateAddress(actor, own.Id, Request(Convert.ToBase64String(own.RowVersion)))).Outcome == Outcome.Success && unit.Saves == 1,
    "Matching version allows the address service to save and commit");
for (var i = 0; i < 9; i++) store.Items.Add(new CustomerAddress { CustomerId = actor.Id });
Check((await addresses.AddAddress(actor, Request())).Outcome == Outcome.Invalid && unit.Saves == 1,
    "Address limit is enforced by the service before adding data");
var replay = Request(); replay.ClientId = foreign.Id;
Check((await addresses.AddAddress(actor, replay)).Outcome == Outcome.Missing,
    "Address creation cannot claim another customer's client ID");
Check(unit.Transactions.All(t => t.Disposed), "Every address operation disposes its transaction, including early returns");
Check((await addresses.Addresses(actor)).Value is List<CustomerAddress> list && list.All(a => a.CustomerId == actor.Id),
    "Address listing is scoped to the actor");
Check(!OrderTransitions.Allows("Pending", "Delivered") && OrderTransitions.Allows("Preparing", "OutForDelivery") &&
    !OrderTransitions.Allows("Delivered", "Cancelled") && !OrderTransitions.Allows("Cancelled", "Confirmed"),
    "Domain policy prevents skipped and terminal order transitions");
var shop = new ShopOptions { DeliveryFee = 15, FreeDeliveryFrom = 100 };
Check(shop.FeeFor(99) == 15 && shop.FeeFor(100) == 0, "Domain pricing policy enforces the free-delivery boundary");
Check(CustomerContacts.Normalize("Mobile", "98765-43210") == "+919876543210" &&
    CustomerContacts.Normalize("Email", "Buyer@Example.test") == "buyer@example.test" &&
    CustomerContacts.Normalize("Unsupported", "buyer@example.test") is null, "Domain contact normalization rejects unsupported types");

var orderStore = new OrderStore(); var orderUnit = new TestUnit(); var notifications = new Notifications(orderUnit);
var shopStore = new TestShopStore();
var shopService = new ShopService(shopStore, orderUnit, shop, TimeProvider.System);
var orders = new OrderService(orderStore, orderStore, shopStore, orderUnit, new Tokens(), shop, notifications);
Check((await orders.PlaceOrder(actor.Id, new OrderCreateRequest(), "invalid")).Outcome == Outcome.Invalid && orderUnit.Transactions.Count == 0,
    "Order service rejects invalid retry keys before opening a transaction");
Check((await orders.PlaceOrder(actor.Id, new OrderCreateRequest { SourceAddressId = foreign.Id }, Guid.NewGuid().ToString())).Outcome == Outcome.Missing && orderStore.StockChanges == 0,
    "Order service rejects missing or foreign addresses before touching inventory");
orderStore.HasVerifiedMobile = false;
Check((await orders.PlaceOrder(actor.Id, new OrderCreateRequest { SourceAddressId = foreign.Id }, Guid.NewGuid().ToString())).Outcome == Outcome.Forbidden && orderStore.StockChanges == 0,
    "Order service requires a verified mobile number before placing an order");
orderStore.HasVerifiedMobile = true;
var closedUpdate = await shopService.UpdateStatus(new ShopStatusUpdateRequest { IsOpen = false, ClosedMessage = "  Closed for festival prep  " });
Check(closedUpdate.Outcome == Outcome.Success && closedUpdate.Value is ShopInfoResponse { IsOpen: false, ClosedMessage: "Closed for festival prep" },
    "Shop service persists closed status with trimmed custom message");
Check((await orders.PlaceOrder(actor.Id, new OrderCreateRequest { SourceAddressId = foreign.Id }, Guid.NewGuid().ToString())).Outcome == Outcome.Unavailable && orderStore.StockChanges == 0,
    "Order service rejects new orders with Unavailable when the shop is closed");
var reopenedUpdate = await shopService.UpdateStatus(new ShopStatusUpdateRequest { IsOpen = true, ClosedMessage = "Should clear" });
Check(reopenedUpdate.Outcome == Outcome.Success && reopenedUpdate.Value is ShopInfoResponse { IsOpen: true, ClosedMessage: null },
    "Shop service clears closed message when reopening the shop");
orderStore.Current = new Order { OrderNumber = "TEST", CustomerName = "Test", CustomerPhone = "9876543210", DeliveryAddress = "Test", OrderStatus = "Delivered" };
Check((await orders.UpdateOrderStatus(1, new OrderStatusUpdateRequest { Status = "Cancelled" })).Outcome == Outcome.Conflict && orderStore.StockChanges == 0,
    "Order service rejects cancelling a delivered order without restocking");
orderStore.Current.OrderStatus = "Pending";
orderStore.Current.OrderItems.Add(new OrderItem { ProductPriceId = 1, Quantity = 2 });
Check((await orders.UpdateOrderStatus(1, new OrderStatusUpdateRequest { Status = "Cancelled" })).Outcome == Outcome.Success && orderStore.StockChanges == 2,
    "Order service restores inventory when cancellation is allowed");
await orders.UpdateOrderStatus(1, new OrderStatusUpdateRequest { Status = "Cancelled" });
Check(orderStore.StockChanges == 2, "Repeating cancellation does not restore inventory twice");
Check(notifications.Calls == 2 && notifications.AllAfterCommit, "Application notifications occur only after transaction commit");
var filtered = await orders.GetOrders(new OrderListFilter(
    Status: " Pending ", CustomerName: " Rajesh ", OrderNumber: " PSH-1 ",
    MinAmount: 100, MaxAmount: 500, SortBy: "AMOUNT", SortDir: "asc", Page: 0, PageSize: 999));
Check(filtered.Outcome == Outcome.Success &&
    orderStore.LastFilter is { Status: "Pending", CustomerName: "Rajesh", OrderNumber: "PSH-1", MinAmount: 100, MaxAmount: 500, SortBy: "amount", SortDir: "asc", Page: 1, PageSize: 100 },
    "Order service trims, normalizes, and clamps multi-criteria order list filters");
Console.WriteLine($"Completed {passed} service/domain checks without a database.");

sealed class TestUnit : IUnitOfWork
{
    public int Saves; public List<TestTransaction> Transactions = [];
    public Task<ITransaction> BeginAsync() { var transaction = new TestTransaction(); Transactions.Add(transaction); return Task.FromResult<ITransaction>(transaction); }
    public Task SaveAsync() { Saves++; return Task.CompletedTask; }
    public Task LockAsync(string resource) => Task.CompletedTask;
}
sealed class TestTransaction : ITransaction
{
    public bool Committed, Disposed;
    public Task CommitAsync() { Committed = true; return Task.CompletedTask; }
    public ValueTask DisposeAsync() { Disposed = true; return ValueTask.CompletedTask; }
}
sealed class AddressStore : ICustomerAddressStore
{
    public List<CustomerAddress> Items = [];
    public Task<List<CustomerAddress>> ListAsync(Guid customerId) => Task.FromResult(Items.Where(a => a.CustomerId == customerId).ToList());
    public Task<CustomerAddress?> FindAsync(Guid id) => Task.FromResult(Items.FirstOrDefault(a => a.Id == id));
    public Task<CustomerAddress?> OwnedAsync(Guid id, Guid customerId) => Task.FromResult(Items.FirstOrDefault(a => a.Id == id && a.CustomerId == customerId));
    public Task<int> CountAsync(Guid customerId) => Task.FromResult(Items.Count(a => a.CustomerId == customerId));
    public Task ClearDefaultsAsync(Guid customerId, Guid except) { foreach (var item in Items.Where(a => a.CustomerId == customerId && a.Id != except)) item.IsDefault = false; return Task.CompletedTask; }
    public void Add(CustomerAddress address) => Items.Add(address);
    public Task<bool> DeleteAsync(Guid id, Guid customerId) => Task.FromResult(Items.RemoveAll(a => a.Id == id && a.CustomerId == customerId) != 0);
}
sealed class OrderStore : IOrderStore, IOrderQueries
{
    public Order? Current; public int StockChanges; public bool HasVerifiedMobile = true; public OrderListFilter? LastFilter;
    public Task<bool> HasVerifiedMobileAsync(Guid customerId) => Task.FromResult(HasVerifiedMobile);
    public Task<CustomerAddress?> AddressAsync(Guid? id, Guid customerId) => Task.FromResult<CustomerAddress?>(null);
    public Task<string?> EmailAsync(Guid id) => Task.FromResult<string?>(null);
    public Task<Dictionary<int, ProductPrice>> VariantsAsync(int[] ids) => throw new NotSupportedException();
    public Task<bool> ReserveAsync(ProductPrice variant, int quantity) => throw new NotSupportedException();
    public void Add(Order order) => Current = order;
    public Task<Order?> ForUpdateAsync(int id) => Task.FromResult(Current);
    public Task RestoreAsync(int id, int quantity) { StockChanges += quantity; return Task.CompletedTask; }
    public Task<Order?> ByKeyAsync(string key) => Task.FromResult<Order?>(null);
    public Task<Page<Order>> ListAsync(OrderListFilter filter) { LastFilter = filter; return Task.FromResult(new Page<Order>([], 0)); }
    public Task<Order?> ByNumberAsync(string number) => throw new NotSupportedException();
    public Task<object> SummaryAsync() => throw new NotSupportedException();
    public Task<Page<Order>> ForCustomerAsync(Guid id, int page) => throw new NotSupportedException();
    public Task<Order?> OwnedAsync(int id, Guid customerId) => throw new NotSupportedException();
    public Task<Order> GetAsync(int id) => throw new NotSupportedException();
}
sealed class Tokens : ITrackingTokens
{
    public string Create(string number) => "test-token";
    public bool Validate(string number, string? token) => token == "test-token";
}
sealed class Notifications(TestUnit unit) : IOrderNotifications
{
    public int Calls; public bool AllAfterCommit = true;
    public Task NewOrderAsync(OrderResponseDto order) => Record();
    public Task StatusChangedAsync(string number, string status, string paymentStatus) => Record();
    private Task Record() { Calls++; AllAfterCommit &= unit.Transactions.Last().Committed; return Task.CompletedTask; }
}
sealed class TestShopStore : IShopStore
{
    public ShopStatus? Current;
    public Task<ShopStatus> GetStatusAsync() => Task.FromResult(Current ?? new ShopStatus { Id = 1, IsOpen = true });
    public Task<ShopStatus?> FindForUpdateAsync() => Task.FromResult(Current);
    public void Add(ShopStatus status) => Current = status;
}
