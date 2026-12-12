namespace PradeepSweetShop.Domain.Models;

public sealed class ShopStatus
{
    public int Id { get; set; } = 1;
    public bool IsOpen { get; set; } = true;
    public string? ClosedMessage { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}
