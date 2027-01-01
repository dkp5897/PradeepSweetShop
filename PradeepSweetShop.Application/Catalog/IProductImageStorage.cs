namespace PradeepSweetShop.Application.Catalog;

public sealed record ProductImageMetadata(int? ProductId = null, string? ProductName = null);

public interface IProductImageStorage
{
    Task<string> UploadAsync(
        Stream content,
        string fileName,
        string contentType,
        string extension,
        CancellationToken cancellationToken,
        ProductImageMetadata? metadata = null);

    Task DeleteAsync(string url, CancellationToken cancellationToken = default);
}
