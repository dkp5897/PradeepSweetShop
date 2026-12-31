using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Infrastructure.Security;
public sealed class AdminTokenIssuer(IConfiguration config, IAdminTokens tokens) : IAdminTokenIssuer
{
    public string Issue(AdminUser user)
    {
        var handler = new JwtSecurityTokenHandler();
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[] {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.GivenName, user.FullName), new Claim(ClaimTypes.Role, user.Role),
                new Claim("password_version", tokens.Version(user.PasswordHash)) }),
            Expires = DateTime.UtcNow.AddMinutes(double.Parse(config["JwtSettings:ExpiryInMinutes"] ?? "360")),
            Issuer = config["JwtSettings:Issuer"], Audience = config["JwtSettings:Audience"],
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["JwtSettings:Secret"]!)), SecurityAlgorithms.HmacSha256Signature)
        };
        return handler.WriteToken(handler.CreateToken(descriptor));
    }
}
public sealed class PasswordSecurity : IPasswordSecurity
{
    public bool Verify(string password, string hash, string salt) => PasswordHasher.VerifyPassword(password, hash, salt);
    public (string Hash, string Salt) Hash(string password) => PasswordHasher.HashPassword(password);
}
