using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PradeepSweetShop.Application.Verification;

namespace PradeepSweetShop.Infrastructure.Verification;

public static class VerificationRegistration
{
    public static IServiceCollection AddVerificationDelivery(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        var mode = configuration["CustomerAuth:DeliveryMode"];
        if (mode == "DevelopmentPickup")
        {
            if (!environment.IsDevelopment())
                throw new InvalidOperationException("Verification pickup is restricted to Development.");
            services.AddSingleton(new DevelopmentPickupDelivery(
                Path.Combine(environment.ContentRootPath, ".local", "verification"), TimeProvider.System));
            services.AddSingleton<IVerificationDelivery>(provider => provider.GetRequiredService<DevelopmentPickupDelivery>());
            services.AddSingleton<IVerificationArtifactCleanup>(provider => provider.GetRequiredService<DevelopmentPickupDelivery>());
            return services;
        }
        if (mode != "Providers") throw new InvalidOperationException("Configure verification delivery mode.");

        var mobileProvider = configuration["CustomerAuth:MobileProvider"];
        if (string.IsNullOrWhiteSpace(mobileProvider)) mobileProvider = "Sms";
        if (mobileProvider is not ("Sms" or "WhatsApp" or "TwoFactor"))
            throw new InvalidOperationException("Configure CustomerAuth:MobileProvider as Sms, WhatsApp, or TwoFactor.");

        services.AddSingleton(configuration.GetSection("CustomerAuth:Smtp").Get<SmtpDeliveryOptions>() ?? new());
        services.AddSingleton(configuration.GetSection("CustomerAuth:Sms").Get<SmsDeliveryOptions>() ?? new());
        services.AddSingleton(configuration.GetSection("CustomerAuth:WhatsApp").Get<WhatsAppDeliveryOptions>() ?? new());
        services.AddSingleton(configuration.GetSection("CustomerAuth:TwoFactor").Get<TwoFactorDeliveryOptions>() ?? new());
        services.AddTransient<SmtpVerificationDelivery>();
        services.AddHttpClient<SmsVerificationDelivery>(client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHttpClient<WhatsAppVerificationDelivery>(client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHttpClient<TwoFactorVerificationDelivery>(client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddTransient<IVerificationDelivery>(provider => new ChannelVerificationDelivery(
            new Dictionary<VerificationChannel, IVerificationDelivery>
            {
                [VerificationChannel.Email] = provider.GetRequiredService<SmtpVerificationDelivery>(),
                [VerificationChannel.Mobile] = mobileProvider switch
                {
                    "WhatsApp" => provider.GetRequiredService<WhatsAppVerificationDelivery>(),
                    "TwoFactor" => provider.GetRequiredService<TwoFactorVerificationDelivery>(),
                    _ => provider.GetRequiredService<SmsVerificationDelivery>()
                }
            }));
        services.AddSingleton<IVerificationArtifactCleanup, NoVerificationArtifacts>();
        return services;
    }
}
