using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using PradeepSweetShop.Application.Catalog;

namespace PradeepSweetShop.Infrastructure.Storage;

public sealed class CloudinaryStorageOptions
{
    public string ApiBaseUrl { get; set; } = "https://api.cloudinary.com";
    public string? CloudName { get; set; }
    public string? ApiKey { get; set; }
    public string? ApiSecret { get; set; }
    public string Folder { get; set; } = "pradeep-sweets/products";
    public string Transformation { get; set; } = "f_auto,q_auto,w_800,h_400,c_fill";
}

public sealed partial class CloudinaryProductImageStorage(
    HttpClient client,
    CloudinaryStorageOptions options,
    TimeProvider clock,
    ILogger<CloudinaryProductImageStorage>? logger = null) : IProductImageStorage
{
    public async Task<string> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        string extension,
        CancellationToken cancellationToken,
        ProductImageMetadata? metadata = null)
    {
        if (!Uri.TryCreate(options.ApiBaseUrl, UriKind.Absolute, out var baseUri) ||
            baseUri.Scheme != Uri.UriSchemeHttps ||
            !string.IsNullOrEmpty(baseUri.UserInfo) ||
            string.IsNullOrWhiteSpace(options.CloudName) || !CloudNamePattern().IsMatch(options.CloudName) ||
            string.IsNullOrWhiteSpace(options.ApiKey) ||
            string.IsNullOrWhiteSpace(options.ApiSecret))
        {
            throw new InvalidOperationException("Configure Cloudinary CloudName, ApiKey, and ApiSecret over HTTPS.");
        }

        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds().ToString();
        var folder = options.Folder?.Trim().Trim('/');
        var tags = BuildTags(metadata);
        var context = BuildContext(metadata);

        // Cloudinary signed uploads require every signed parameter to be sorted alphabetically.
        var paramsToSign = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["timestamp"] = timestamp
        };
        if (!string.IsNullOrWhiteSpace(folder)) paramsToSign["folder"] = folder;
        if (!string.IsNullOrWhiteSpace(tags)) paramsToSign["tags"] = tags;
        if (!string.IsNullOrWhiteSpace(context)) paramsToSign["context"] = context;

        var signatureBase = string.Join("&", paramsToSign.Select(kv => $"{kv.Key}={kv.Value}")) + options.ApiSecret;
        var signature = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(signatureBase))).ToLowerInvariant();

        using var form = new MultipartFormDataContent();
        using var streamContent = new StreamContent(content);
        streamContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        form.Add(streamContent, "file", $"{Guid.NewGuid():N}{extension}");
        form.Add(new StringContent(options.ApiKey), "api_key");
        form.Add(new StringContent(timestamp), "timestamp");
        form.Add(new StringContent(signature), "signature");
        if (!string.IsNullOrWhiteSpace(folder)) form.Add(new StringContent(folder), "folder");
        if (!string.IsNullOrWhiteSpace(tags)) form.Add(new StringContent(tags), "tags");
        if (!string.IsNullOrWhiteSpace(context)) form.Add(new StringContent(context), "context");

        var endpoint = new Uri(baseUri, $"/v1_1/{options.CloudName}/image/upload");
        using var response = await client.PostAsync(endpoint, form, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            string? providerError = null;
            try
            {
                using var errorDoc = JsonDocument.Parse(body);
                if (errorDoc.RootElement.TryGetProperty("error", out var errorObj) &&
                    errorObj.TryGetProperty("message", out var messageProp))
                {
                    providerError = messageProp.GetString();
                }
            }
            catch (JsonException) { }

            logger?.LogWarning(
                "Cloudinary upload failed with HTTP {StatusCode}. Reason: {Reason}",
                (int)response.StatusCode,
                providerError ?? "No error details returned");
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(providerError)
                    ? $"Cloudinary image upload failed (HTTP {(int)response.StatusCode})."
                    : $"Cloudinary image upload failed: {providerError}");
        }

        string? secureUrl;
        try
        {
            using var doc = JsonDocument.Parse(body);
            secureUrl = doc.RootElement.TryGetProperty("secure_url", out var urlProp) ? urlProp.GetString() : null;
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("Cloudinary returned an invalid upload response.");
        }

        if (string.IsNullOrWhiteSpace(secureUrl))
        {
            throw new InvalidOperationException("Cloudinary response did not include an image URL.");
        }

        return ApplyTransformation(secureUrl, options.Transformation);
    }

    public async Task DeleteAsync(string url, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.CloudName) ||
            string.IsNullOrWhiteSpace(options.ApiKey) ||
            string.IsNullOrWhiteSpace(options.ApiSecret) ||
            !Uri.TryCreate(options.ApiBaseUrl, UriKind.Absolute, out var baseUri) ||
            baseUri.Scheme != Uri.UriSchemeHttps)
        {
            return;
        }

        var publicId = ExtractPublicId(url, options.CloudName);
        if (string.IsNullOrWhiteSpace(publicId)) return;

        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds().ToString();
        var paramsToSign = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["invalidate"] = "true",
            ["public_id"] = publicId,
            ["timestamp"] = timestamp
        };
        var signatureBase = string.Join("&", paramsToSign.Select(kv => $"{kv.Key}={kv.Value}")) + options.ApiSecret;
        var signature = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(signatureBase))).ToLowerInvariant();

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["public_id"] = publicId,
            ["invalidate"] = "true",
            ["api_key"] = options.ApiKey,
            ["timestamp"] = timestamp,
            ["signature"] = signature
        });

        try
        {
            var endpoint = new Uri(baseUri, $"/v1_1/{options.CloudName}/image/destroy");
            using var response = await client.PostAsync(endpoint, form, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger?.LogWarning(
                    "Cloudinary delete failed for public_id {PublicId} with HTTP {StatusCode}.",
                    publicId,
                    (int)response.StatusCode);
            }
            else
            {
                logger?.LogInformation("Deleted removed product image from Cloudinary: {PublicId}", publicId);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger?.LogWarning(ex, "Cloudinary delete failed for public_id {PublicId}.", publicId);
        }
    }

    public static string? ExtractPublicId(string? url, string cloudName)
    {
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(cloudName)) return null;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return null;
        if (!string.Equals(uri.Host, "res.cloudinary.com", StringComparison.OrdinalIgnoreCase)) return null;

        var expectedPrefix = $"/{cloudName}/image/upload/";
        var path = uri.AbsolutePath;
        if (!path.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase)) return null;

        var remainder = path[expectedPrefix.Length..];
        var segments = remainder.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();

        // Skip leading transformation segments (e.g. f_auto,q_auto,w_800,h_400,c_fill)
        // and optional version segment (e.g. v1700000000).
        while (segments.Count > 1 && (segments[0].Contains(',') || VersionSegmentPattern().IsMatch(segments[0])))
        {
            segments.RemoveAt(0);
        }
        if (segments.Count == 0) return null;

        var joined = Uri.UnescapeDataString(string.Join("/", segments));
        var lastSlash = joined.LastIndexOf('/');
        var lastDot = joined.LastIndexOf('.');
        if (lastDot > lastSlash)
        {
            joined = joined[..lastDot];
        }
        return string.IsNullOrWhiteSpace(joined) ? null : joined;
    }

    private static string? BuildTags(ProductImageMetadata? metadata)
    {
        if (metadata is null) return null;
        var tags = new List<string>();
        if (metadata.ProductId is > 0)
        {
            tags.Add($"product-{metadata.ProductId.Value}");
        }
        var slug = Slugify(metadata.ProductName);
        if (!string.IsNullOrWhiteSpace(slug))
        {
            tags.Add(slug);
        }
        return tags.Count > 0 ? string.Join(",", tags) : null;
    }

    private static string? BuildContext(ProductImageMetadata? metadata)
    {
        if (metadata is null) return null;
        var parts = new List<string>();
        if (metadata.ProductId is > 0)
        {
            parts.Add($"product_id={metadata.ProductId.Value}");
        }
        var safeName = SanitizeContextValue(metadata.ProductName);
        if (!string.IsNullOrWhiteSpace(safeName))
        {
            parts.Add($"product_name={safeName}");
        }
        return parts.Count > 0 ? string.Join("|", parts) : null;
    }

    private static string Slugify(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        var lower = input.Trim().ToLowerInvariant();
        var slug = NonSlugChars().Replace(lower, "-").Trim('-');
        return slug.Length > 60 ? slug[..60].Trim('-') : slug;
    }

    private static string SanitizeContextValue(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        var cleaned = input.Replace("|", " ").Replace("=", " ").Trim();
        return cleaned.Length > 100 ? cleaned[..100].Trim() : cleaned;
    }

    private static string ApplyTransformation(string secureUrl, string? transformation)
    {
        if (string.IsNullOrWhiteSpace(transformation)) return secureUrl;
        const string marker = "/upload/";
        var index = secureUrl.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0) return secureUrl;
        var clean = transformation.Trim().Trim('/');
        return secureUrl.Insert(index + marker.Length, $"{clean}/");
    }

    [GeneratedRegex(@"^[a-zA-Z0-9_-]{2,64}$")]
    private static partial Regex CloudNamePattern();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonSlugChars();

    [GeneratedRegex(@"^v[0-9]+$")]
    private static partial Regex VersionSegmentPattern();
}
