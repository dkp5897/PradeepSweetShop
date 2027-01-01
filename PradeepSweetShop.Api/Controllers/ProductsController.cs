using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PradeepSweetShop.Api.Helpers;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;
using PradeepSweetShop.Application.Catalog;

namespace PradeepSweetShop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(IProductService service, IProductImageStorage imageStorage, ILogger<ProductsController> logger) : ControllerBase
{
    private const long MaxImageBytes = 5 * 1024 * 1024;
    private static readonly Dictionary<string, string> AllowedMimeExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
    };

    [HttpGet]
    public async Task<IActionResult> GetProducts([FromQuery] int? categoryId, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 24) =>
        (await service.GetProducts(categoryId, search, page, pageSize)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpGet("admin")]
    public async Task<IActionResult> GetProductsForAdmin() =>
        (await service.GetProductsForAdmin()).ToAction(this);

    [HttpGet("{id}")]
    public async Task<IActionResult> GetProduct(int id) =>
        (await service.GetProduct(id)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpPost("upload-image")]
    [RequestSizeLimit(MaxImageBytes + 64 * 1024)]
    public async Task<IActionResult> UploadImage(
        IFormFile? file,
        [FromForm] int? productId,
        [FromForm] string? productName,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { message = "Please select an image file to upload." });
        if (file.Length > MaxImageBytes)
            return BadRequest(new { message = "Image must be 5 MB or smaller." });
        if (!AllowedMimeExtensions.TryGetValue(file.ContentType, out var extension))
            return BadRequest(new { message = "Only WebP, JPG, and PNG images are allowed." });

        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (!HasValidImageSignature(header.AsSpan(0, read), extension))
            return BadRequest(new { message = "The uploaded file does not appear to be a valid image." });

        await using var combined = new MemoryStream((int)file.Length);
        await combined.WriteAsync(header.AsMemory(0, read), cancellationToken);
        await input.CopyToAsync(combined, cancellationToken);
        combined.Position = 0;

        try
        {
            var metadata = new ProductImageMetadata(productId, productName);
            var url = await imageStorage.UploadAsync(combined, file.FileName, file.ContentType, extension, cancellationToken, metadata);
            return Ok(new { url });
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "Product image upload failed for file {FileName} ({ContentType}, {Size} bytes).",
                file.FileName, file.ContentType, file.Length);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = ex.Message });
        }
    }

    private static bool HasValidImageSignature(ReadOnlySpan<byte> bytes, string extension) => extension switch
    {
        ".jpg" => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
        ".png" => bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
        ".webp" => bytes.Length >= 12 &&
                   bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F' &&
                   bytes[8] == (byte)'W' && bytes[9] == (byte)'E' && bytes[10] == (byte)'B' && bytes[11] == (byte)'P',
        _ => false,
    };

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<IActionResult> CreateProduct([FromBody] ProductCreateUpdateRequest request) =>
        (await service.CreateProduct(request)).ToAction(this, nameof(GetProduct));

    [Authorize(Roles = "Admin")]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateProduct(int id, [FromBody] ProductCreateUpdateRequest request) =>
        (await service.UpdateProduct(id, request)).ToAction(this);

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteProduct(int id) =>
        (await service.DeleteProduct(id)).ToAction(this);

}
