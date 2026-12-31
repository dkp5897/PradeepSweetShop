using PradeepSweetShop.Application.Catalog;
using PradeepSweetShop.Application.Customers;
using PradeepSweetShop.Application.Orders;
using PradeepSweetShop.Application.Reviews;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Application.Shop;
using PradeepSweetShop.Api.Hubs;
namespace PradeepSweetShop.Api.Helpers;

public static class ApplicationRegistration
{
    public static IServiceCollection AddShopApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ICustomerVerificationService, CustomerVerificationService>();
        services.AddScoped<ICustomerProfileService, CustomerProfileService>();
        services.AddScoped<ICustomerAddressService, CustomerAddressService>();
        services.AddScoped<ICustomerSessionService, CustomerSessionService>();
        services.AddScoped<ICustomerSessionValidator, CustomerSessionValidator>();
        services.AddScoped<IOrderService, OrderService>();
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IAdminAuthService, AdminAuthService>();
        services.AddScoped<IShopService, ShopService>();
        services.AddScoped<IOrderNotifications, OrderNotifications>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICustomerSessionTransport, CustomerCookieTransport>();
        return services;
    }
}
