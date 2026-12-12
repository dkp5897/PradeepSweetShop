using System.Net;
using System.Net.Mail;
using PradeepSweetShop.Application.Verification;

namespace PradeepSweetShop.Infrastructure.Verification;

public sealed class SmtpDeliveryOptions
{
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? From { get; set; }
}

public sealed class SmtpVerificationDelivery(SmtpDeliveryOptions options) : IVerificationDelivery
{
    public async Task SendAsync(VerificationMessage message, CancellationToken cancellationToken)
    {
        if (message.Channel != VerificationChannel.Email)
            throw new InvalidOperationException("SMTP supports email verification only.");
        if (string.IsNullOrWhiteSpace(options.Host) || options.Port is < 1 or > 65535 ||
            string.IsNullOrWhiteSpace(options.From))
            throw new InvalidOperationException("Email delivery is not configured.");
        using var client = new SmtpClient(options.Host, options.Port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(options.Username, options.Password)
        };
        using var email = new MailMessage(options.From, message.Destination,
            "Your Pradeep Sweets verification code",
            $"Your verification code is {message.Code}. It expires in 5 minutes. Do not share it.");
        await client.SendMailAsync(email, cancellationToken);
    }
}
