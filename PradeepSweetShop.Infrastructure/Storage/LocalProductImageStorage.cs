using PradeepSweetShop.Application.Catalog;

namespace PradeepSweetShop.Infrastructure.Storage;

public sealed class LocalProductImageStorage(string webRootPath) : IProductImageStorage
{
    public async Task<string> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        string extension,
        CancellationToken cancellationToken,
        ProductImageMetadata? metadata = null)
    {
        var uploadDir = Path.Combine(webRootPath, "uploads", "products");
        Directory.CreateDirectory(uploadDir);

        var storedName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(uploadDir, storedName);

        await using var output = File.Create(fullPath);
        await content.CopyToAsync(output, cancellationToken);
        return $"/uploads/products/{storedName}";
    }

    public Task DeleteAsync(string url, CancellationToken cancellationToken = default)
    {
        const string prefix = "/uploads/products/";
        if (string.IsNullOrWhiteSpace(url) ||
            !url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
            url.Contains("..", StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        var fileName = Path.GetFileName(url[prefix.Length..]);
        if (string.IsNullOrWhiteSpace(fileName)) return Task.CompletedTask;

        var fullPath = Path.Combine(webRootPath, "uploads", "products", fileName);
        try
        {
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return Task.CompletedTask;
    }
}
