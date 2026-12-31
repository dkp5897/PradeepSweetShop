using Microsoft.EntityFrameworkCore;
using PradeepSweetShop.Application.Security;
using PradeepSweetShop.Domain.Models;
namespace PradeepSweetShop.Infrastructure.Data;
public sealed class EfAdminStore(ApplicationDbContext db) : IAdminStore
{
    public async Task<AdminUser?> FindAsync(int id) => await db.AdminUsers.FindAsync(id);
    public Task<AdminUser?> ByNameAsync(string username) => db.AdminUsers.FirstOrDefaultAsync(u => u.Username == username);
    public Task<List<AdminUser>> AdministratorsAsync() => db.AdminUsers.AsNoTracking().Where(a => a.Role == "Admin").ToListAsync();
}
