using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Application.Security;

public interface IAdminStore
{
    Task<AdminUser?> FindAsync(int id);
    Task<AdminUser?> ByNameAsync(string username);
    Task<List<AdminUser>> AdministratorsAsync();
}
public interface IAdminAuthService
{
    Task<AppResult> Login(AdminLoginRequest request);
    Task<AppResult> ChangePassword(int id, AdminPasswordRequest request);
    Task<bool> ValidateSession(int id, string? passwordVersion);
}
