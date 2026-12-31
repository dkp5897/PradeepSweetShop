using System.Net.Http.Headers;
using System.Net.Http.Json;
using PradeepSweetShop.Application.Verification;

namespace PradeepSweetShop.Infrastructure.Verification;

public sealed class SmsDeliveryOptions
{
    public string? Endpoint { get; set; }
    public string? ApiKey { get; set; }
}

public sealed class SmsVerificationDelivery(HttpClient client, SmsDeliveryOptions options) : IVerificationDelivery
{
    public async Task SendAsync(VerificationMessage message, CancellationToken cancellationToken)
    {
        if (message.Channel != VerificationChannel.Mobile)
            throw new InvalidOperationException("SMS supports mobile verification only.");
        if (!Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            !string.IsNullOrEmpty(uri.UserInfo) || string.IsNullOrWhiteSpace(options.ApiKey))
            throw new InvalidOperationException("Configure an HTTPS SMS delivery gateway and API key.");
        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = JsonContent.Create(new { destination = message.Destination,
                message = $"Your Pradeep Sweets code is {message.Code}. Valid for 5 minutes. Do not share it." })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("SMS delivery failed.");
    }
}
