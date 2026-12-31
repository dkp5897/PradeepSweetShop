using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using PradeepSweetShop.Application.Customers;
namespace PradeepSweetShop.Api.Helpers;
public sealed class CustomerSecurity(IConfiguration configuration, IWebHostEnvironment environment)
{
    public const string Scheme = "Customer";
    public bool SecureCookies => !environment.IsDevelopment() || !configuration.GetValue<bool>("CustomerAuth:AllowInsecureDevelopmentCookies");
    public string SessionCookie => SecureCookies ? "__Host-psh-customer" : "psh-customer-dev";
    public string ChallengeCookie => SecureCookies ? "__Host-psh-verification" : "psh-verification-dev";
    public CookieOptions Cookie(DateTimeOffset? expires = null) => new()
    {
        HttpOnly = true, Secure = SecureCookies, SameSite = SameSiteMode.Strict, Path = "/", Expires = expires,
        IsEssential = true
    };
}

public sealed class CustomerSessionHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, ICustomerSessionValidator sessions, CustomerSecurity cookies)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identity = await sessions.Validate(Request.Cookies[cookies.SessionCookie]);
        if (identity is null) return AuthenticateResult.NoResult();
        var claims = new[] {
            new Claim(ClaimTypes.NameIdentifier, identity.CustomerId.ToString()),
            new Claim(ClaimTypes.Name, identity.FullName), new Claim(ClaimTypes.Role, "Customer"),
            new Claim("session_id", identity.SessionId.ToString()), new Claim("verified_at", identity.VerifiedAtUtc.ToString("O")) };
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
    }
}