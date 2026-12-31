using Microsoft.Extensions.DependencyInjection;
using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.Catalog;
using PradeepSweetShop.Application.Customers;
using PradeepSweetShop.Application.Orders;
using PradeepSweetShop.Application.Reviews;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Application.Shop;
using PradeepSweetShop.Infrastructure.Data;
using PradeepSweetShop.Infrastructure.Security;

namespace PradeepSweetShop.Infrastructure;
public static class ServiceRegistration
{
    public static IServiceCollection AddShopInfrastructure(this IServiceCollection services)
    {
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddScoped<EfCustomerStore>();
        services.AddScoped<IVerificationStore>(p => p.GetRequiredService<EfCustomerStore>());
        services.AddScoped<ICustomerProfileStore>(p => p.GetRequiredService<EfCustomerStore>());
        services.AddScoped<ICustomerAddressStore>(p => p.GetRequiredService<EfCustomerStore>());
        services.AddScoped<ICustomerSessionStore>(p => p.GetRequiredService<EfCustomerStore>());
        services.AddScoped<EfOrderStore>();
        services.AddScoped<IOrderStore>(p => p.GetRequiredService<EfOrderStore>());
        services.AddScoped<IOrderQueries>(p => p.GetRequiredService<EfOrderStore>());
        services.AddScoped<ICatalogStore, EfCatalogStore>();
        services.AddScoped<IReviewStore, EfReviewStore>();
        services.AddScoped<IAdminStore, EfAdminStore>();
        services.AddScoped<IShopStore, EfShopStore>();
        services.AddSingleton<IVerificationSecurity, VerificationSecurity>();
        services.AddSingleton<ITrackingTokens, TrackingTokens>();
        services.AddSingleton<IAdminTokens, AdminTokens>();
        services.AddSingleton<IPasswordSecurity, PasswordSecurity>();
        services.AddSingleton<IAdminTokenIssuer, AdminTokenIssuer>();
        return services;
    }
}
