using PradeepSweetShop.Application.Security;
namespace PradeepSweetShop.Api.Helpers;

public sealed class CustomerCookieTransport(IHttpContextAccessor accessor, CustomerSecurity cookies) : ICustomerSessionTransport
{
    private HttpContext Http => accessor.HttpContext ?? throw new InvalidOperationException("No customer request.");
    public string? ChallengeToken => Http.Request.Cookies[cookies.ChallengeCookie];
    public string? SessionToken => Http.Request.Cookies[cookies.SessionCookie];
    public void SetChallenge(string token, DateTime expires) => Http.Response.Cookies.Append(cookies.ChallengeCookie, token, cookies.Cookie(new DateTimeOffset(expires, TimeSpan.Zero)));
    public void SetSession(string token, DateTime expires) => Http.Response.Cookies.Append(cookies.SessionCookie, token, cookies.Cookie(new DateTimeOffset(expires, TimeSpan.Zero)));
    public void ClearChallenge() => Http.Response.Cookies.Delete(cookies.ChallengeCookie, cookies.Cookie());
    public void ClearSession() => Http.Response.Cookies.Delete(cookies.SessionCookie, cookies.Cookie());
}
