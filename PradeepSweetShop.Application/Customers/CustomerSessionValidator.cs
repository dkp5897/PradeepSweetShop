using PradeepSweetShop.Application.Security;

namespace PradeepSweetShop.Application.Customers;

public sealed record CustomerIdentity(Guid CustomerId, string FullName, Guid SessionId, DateTime VerifiedAtUtc);
public interface ICustomerSessionValidator { Task<CustomerIdentity?> Validate(string? token); }
public sealed class CustomerSessionValidator(ICustomerSessionStore sessions, ICustomerProfileStore profiles,
    IVerificationSecurity security, TimeProvider clock) : ICustomerSessionValidator
{
    public async Task<CustomerIdentity?> Validate(string? token)
    {
        if (token?.Length != 64 || token.Any(c => !Uri.IsHexDigit(c))) return null;
        var now = clock.GetUtcNow().UtcDateTime;
        var session = await sessions.FindActiveAsync(security.Hash(token), now);
        if (session is null) return null;
        var customer = await profiles.CustomerAsync(session.CustomerId);
        if (customer.Status != "Active" || customer.Role != "Customer") return null;
        if (session.LastSeenAtUtc < now.AddMinutes(-5)) await sessions.TouchAsync(session.Id, now);
        return new(customer.Id, customer.FullName, session.Id, session.CreatedAtUtc);
    }
}
