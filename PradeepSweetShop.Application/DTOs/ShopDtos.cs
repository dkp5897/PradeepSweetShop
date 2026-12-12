using System.ComponentModel.DataAnnotations;

namespace PradeepSweetShop.Application.DTOs;

public sealed class ShopInfoResponse
{
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string OpeningHours { get; set; } = "";
    public string[] DeliveryPincodes { get; set; } = [];
    public decimal MinimumOrder { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal FreeDeliveryFrom { get; set; }
    public int EstimatedDeliveryMinutes { get; set; }
    public bool IsOpen { get; set; } = true;
    public string? ClosedMessage { get; set; }
    public DateTime StatusUpdatedAtUtc { get; set; }
}

public sealed class ShopStatusUpdateRequest
{
    public bool IsOpen { get; set; }
    [StringLength(250)]
    public string? ClosedMessage { get; set; }
}
