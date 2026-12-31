using System.Text.Json;
using System.Text.RegularExpressions;
using PradeepSweetShop.Application.Verification;

namespace PradeepSweetShop.Infrastructure.Verification;

public sealed class TwoFactorDeliveryOptions
{
    public string ApiBaseUrl { get; set; } = "https://2factor.in";
    public string? ApiKey { get; set; }
    public string Channel { get; set; } = "SMS";
    public string? TemplateName { get; set; }
}

public sealed partial class TwoFactorVerificationDelivery(HttpClient client, TwoFactorDeliveryOptions options)
    : IVerificationDelivery
{
    public async Task SendAsync(VerificationMessage message, CancellationToken cancellationToken)
    {
        if (message.Channel != VerificationChannel.Mobile)
            throw new InvalidOperationException("2Factor supports mobile verification only.");

        var channel = options.Channel?.Trim().ToUpperInvariant();
        if (!Uri.TryCreate(options.ApiBaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != "https" ||
            !string.IsNullOrEmpty(baseUri.UserInfo) ||
            string.IsNullOrWhiteSpace(options.ApiKey) || !ApiKeyPattern().IsMatch(options.ApiKey) ||
            channel is not ("SMS" or "VOICE") ||
            (!string.IsNullOrWhiteSpace(options.TemplateName) && !TemplateNamePattern().IsMatch(options.TemplateName)))
            throw new InvalidOperationException("Configure 2Factor HTTPS base URL, API key, and channel (SMS or VOICE).");

        var recipient = message.Destination.TrimStart('+');
        if (!RecipientPattern().IsMatch(recipient) || !CodePattern().IsMatch(message.Code))
            throw new InvalidOperationException("Invalid 2Factor recipient or verification code.");

        var path = channel == "SMS" && !string.IsNullOrWhiteSpace(options.TemplateName)
            ? $"/API/V1/{options.ApiKey}/SMS/{recipient}/{message.Code}/{options.TemplateName}"
            : $"/API/V1/{options.ApiKey}/{channel}/{recipient}/{message.Code}";

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, path));
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException("2Factor delivery failed.");

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("Status", out var status) ||
                !string.Equals(status.GetString(), "Success", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("2Factor delivery failed.");
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("2Factor delivery failed.");
        }
    }

    [GeneratedRegex(@"^[A-Za-z0-9_-]{8,128}$")]
    private static partial Regex ApiKeyPattern();
    [GeneratedRegex(@"^[A-Za-z0-9_-]{1,128}$")]
    private static partial Regex TemplateNamePattern();
    [GeneratedRegex(@"^[1-9][0-9]{7,14}$")]
    private static partial Regex RecipientPattern();
    [GeneratedRegex(@"^[0-9]{4,8}$")]
    private static partial Regex CodePattern();
}
