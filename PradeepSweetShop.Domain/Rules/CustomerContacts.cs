using System.Net.Mail;

namespace PradeepSweetShop.Domain.Rules;

public static class CustomerContacts
{
    public static string? Normalize(string type, string input)
    {
        if (type == "Mobile") return PhoneNumbers.Normalize(input.Trim()) is { } mobile ? "+91" + mobile : null;
        var email = input.Trim();
        if (type != "Email" || email.Length > 254 || !MailAddress.TryCreate(email, out var address) || address.Address != email) return null;
        return email.ToLowerInvariant();
    }
}
