using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using PradeepSweetShop.Application.Verification;

namespace PradeepSweetShop.Infrastructure.Verification;

public sealed class WhatsAppDeliveryOptions
{
    public string ApiBaseUrl { get; set; } = "https://graph.facebook.com";
    public string ApiVersion { get; set; } = "v22.0";
    public string? PhoneNumberId { get; set; }
    public string? AccessToken { get; set; }
    public string? TemplateName { get; set; }
    public string LanguageCode { get; set; } = "en_US";
    public bool IncludeCopyCodeButton { get; set; } = true;
}

public sealed partial class WhatsAppVerificationDelivery(HttpClient client, WhatsAppDeliveryOptions options)
    : IVerificationDelivery
{
    public async Task SendAsync(VerificationMessage message, CancellationToken cancellationToken)
    {
        if (message.Channel != VerificationChannel.Mobile)
            throw new InvalidOperationException("WhatsApp supports mobile verification only.");

        if (!Uri.TryCreate(options.ApiBaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != "https" ||
            !string.IsNullOrEmpty(baseUri.UserInfo) ||
            string.IsNullOrWhiteSpace(options.ApiVersion) || !ApiVersionPattern().IsMatch(options.ApiVersion) ||
            string.IsNullOrWhiteSpace(options.PhoneNumberId) || !PhoneNumberIdPattern().IsMatch(options.PhoneNumberId) ||
            string.IsNullOrWhiteSpace(options.AccessToken) ||
            string.IsNullOrWhiteSpace(options.TemplateName) || !TemplateNamePattern().IsMatch(options.TemplateName) ||
            string.IsNullOrWhiteSpace(options.LanguageCode) || !LanguageCodePattern().IsMatch(options.LanguageCode))
            throw new InvalidOperationException("Configure Meta WhatsApp Cloud API phone number ID, access token, and authentication template.");

        var recipient = message.Destination.TrimStart('+');
        if (!RecipientPattern().IsMatch(recipient))
            throw new InvalidOperationException("Invalid WhatsApp recipient number.");

        var components = new List<object>
        {
            new
            {
                type = "body",
                parameters = new object[] { new { type = "text", text = message.Code } }
            }
        };
        if (options.IncludeCopyCodeButton)
        {
            components.Add(new
            {
                type = "button",
                sub_type = "url",
                index = "0",
                parameters = new object[] { new { type = "text", text = message.Code } }
            });
        }

        var endpoint = new Uri(baseUri, $"/{options.ApiVersion}/{options.PhoneNumberId}/messages");
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(new
            {
                messaging_product = "whatsapp",
                recipient_type = "individual",
                to = recipient,
                type = "template",
                template = new
                {
                    name = options.TemplateName,
                    language = new { code = options.LanguageCode },
                    components
                }
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.AccessToken);
        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("WhatsApp delivery failed.");
    }

    [GeneratedRegex(@"^v[0-9]+\.[0-9]+$")]
    private static partial Regex ApiVersionPattern();
    [GeneratedRegex(@"^[0-9]{5,30}$")]
    private static partial Regex PhoneNumberIdPattern();
    [GeneratedRegex(@"^[a-z0-9_]{1,512}$")]
    private static partial Regex TemplateNamePattern();
    [GeneratedRegex(@"^[a-zA-Z]{2,3}(_[a-zA-Z]{2})?$")]
    private static partial Regex LanguageCodePattern();
    [GeneratedRegex(@"^[1-9][0-9]{7,14}$")]
    private static partial Regex RecipientPattern();
}
