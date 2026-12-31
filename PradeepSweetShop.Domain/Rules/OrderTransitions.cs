namespace PradeepSweetShop.Domain.Rules;

public static class OrderTransitions
{
    public static bool Allows(string current, string next) => current == next || current switch
    {
        "Pending" => next is "Confirmed" or "Cancelled",
        "Confirmed" => next is "Preparing" or "Cancelled",
        "Preparing" => next is "OutForDelivery" or "Cancelled",
        "OutForDelivery" => next is "Delivered" or "Cancelled",
        _ => false
    };
    public static string PaymentStatus(string status) => status == "Delivered" ? "Completed" : status == "Cancelled" ? "Cancelled" : "Pending";
}
