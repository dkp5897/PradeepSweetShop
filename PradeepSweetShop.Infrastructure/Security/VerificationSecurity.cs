using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using PradeepSweetShop.Application.Security;

namespace PradeepSweetShop.Infrastructure.Security;

public sealed class VerificationSecurity(IConfiguration configuration) : IVerificationSecurity
{
    public byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
    public byte[] Verifier(Guid id, string code) => HMACSHA256.HashData(Encoding.UTF8.GetBytes(configuration["CustomerAuth:VerificationKey"]!), Encoding.UTF8.GetBytes($"otp:v1:{id:D}:{code}"));
    public string RandomToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public string RandomCode() => RandomNumberGenerator.GetInt32(1000000).ToString("D6");
}
