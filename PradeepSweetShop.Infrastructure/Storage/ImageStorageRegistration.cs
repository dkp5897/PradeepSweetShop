using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PradeepSweetShop.Application.Catalog;

namespace PradeepSweetShop.Infrastructure.Storage;

public static class ImageStorageRegistration
{
    public static IServiceCollection AddProductImageStorage(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        string? webRootPath = null)
    {
        var provider = configuration["ImageStorage:Provider"];
        if (string.IsNullOrWhiteSpace(provider))
        {
            provider = "Local";
        }

        if (string.Equals(provider, "Cloudinary", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton(configuration.GetSection("ImageStorage:Cloudinary").Get<CloudinaryStorageOptions>() ?? new());
            services.AddHttpClient<CloudinaryProductImageStorage>(client => client.Timeout = TimeSpan.FromSeconds(30))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
            services.AddTransient<IProductImageStorage>(sp => sp.GetRequiredService<CloudinaryProductImageStorage>());
            return services;
        }

        if (!string.Equals(provider, "Local", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Configure ImageStorage:Provider as Local or Cloudinary.");
        }

        var webRoot = string.IsNullOrWhiteSpace(webRootPath)
            ? Path.Combine(environment.ContentRootPath, "wwwroot")
            : webRootPath;
        services.AddSingleton<IProductImageStorage>(new LocalProductImageStorage(webRoot));
        return services;
    }
}
