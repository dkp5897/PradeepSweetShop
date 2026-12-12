using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using static PradeepSweetShop.Application.Common.AppResult;
namespace PradeepSweetShop.Application.Security;
public sealed class AdminAuthService(IAdminStore store, IPasswordSecurity passwords,
    IAdminTokenIssuer issuer, IAdminTokens tokens, IUnitOfWork unit, TimeProvider clock) : IAdminAuthService
{
    public async Task<AppResult> Login(AdminLoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            return BadRequest(new { message = "Username and password are required." });
        var user = await store.ByNameAsync(request.Username);
        if (user is null || !passwords.Verify(request.Password, user.PasswordHash, user.Salt))
            return Unauthorized(new { message = "Invalid username or password." });
        var token = issuer.Issue(user);
        user.LastLogin = clock.GetUtcNow().UtcDateTime;
        await unit.SaveAsync();
        return Ok(new AdminLoginResponse { Token = token, Username = user.Username, FullName = user.FullName });
    }
    public async Task<AppResult> ChangePassword(int id, AdminPasswordRequest request)
    {
        var user = await store.FindAsync(id);
        if (user is null || !passwords.Verify(request.CurrentPassword, user.PasswordHash, user.Salt))
            return BadRequest(new { message = "The current password is incorrect." });
        if (request.NewPassword == request.CurrentPassword) return BadRequest(new { message = "Choose a different password." });
        if (request.NewPassword is "admin123" or "adminpassword123") return BadRequest(new { message = "Choose a unique password instead of the previous development password." });
        var (hash, salt) = passwords.Hash(request.NewPassword);
        user.PasswordHash = hash; user.Salt = salt;
        await unit.SaveAsync();
        return Ok(new { message = "Password changed. Sign in again with your new password." });
    }
    public async Task<bool> ValidateSession(int id, string? passwordVersion)
    {
        var user = await store.FindAsync(id);
        return user?.Role == "Admin" && passwordVersion == tokens.Version(user.PasswordHash);
    }
}
