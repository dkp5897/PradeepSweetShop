using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Application.Security;

public interface IVerificationSecurity
{
    byte[] Hash(string value);
    byte[] Verifier(Guid id, string code);
    string RandomToken();
    string RandomCode();
}
public interface ITrackingTokens { string Create(string orderNumber); bool Validate(string orderNumber, string? token); }
public interface IAdminTokens { string Version(string passwordHash); }
public interface IPasswordSecurity
{
    bool Verify(string password, string hash, string salt);
    (string Hash, string Salt) Hash(string password);
}
public interface IAdminTokenIssuer { string Issue(AdminUser user); }

public sealed record CustomerActor(Guid Id, Guid SessionId, DateTime? VerifiedAtUtc)
{
    public bool RecentlyVerified(DateTime now) => VerifiedAtUtc > now.AddMinutes(-5);
}
public interface ICustomerSessionTransport
{
    string? ChallengeToken { get; }
    string? SessionToken { get; }
    void SetChallenge(string token, DateTime expires);
    void SetSession(string token, DateTime expires);
    void ClearChallenge();
    void ClearSession();
}
