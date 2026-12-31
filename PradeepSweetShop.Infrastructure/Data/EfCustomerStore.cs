using Microsoft.EntityFrameworkCore;
using PradeepSweetShop.Application.Customers;
using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Infrastructure.Data;

public sealed class EfCustomerStore(ApplicationDbContext db) : IVerificationStore, ICustomerProfileStore, ICustomerAddressStore, ICustomerSessionStore
{
    public async Task<(int Daily, int Hourly, bool CoolingDown)> RecentAsync(string type, string destination, DateTime now)
    {
        var query = db.VerificationChallenges.Where(c => c.ContactType == type && c.NormalizedDestination == destination && c.CreatedAtUtc > now.AddHours(-24));
        return (await query.CountAsync(), await query.CountAsync(c => c.CreatedAtUtc > now.AddHours(-1)), await query.AnyAsync(c => c.CreatedAtUtc > now.AddSeconds(-60)));
    }
    public async Task SupersedeAsync(string type, string destination, DateTime now) =>
        await db.VerificationChallenges.Where(c => c.ContactType == type && c.NormalizedDestination == destination && c.ConsumedAtUtc == null).ExecuteUpdateAsync(u => u.SetProperty(c => c.ConsumedAtUtc, now));
    public void Add(VerificationChallenge value) => db.VerificationChallenges.Add(value);
    public Task<VerificationChallenge?> FindForUpdateAsync(Guid id) => db.VerificationChallenges.FromSqlInterpolated($"SELECT * FROM VerificationChallenges WITH (UPDLOCK, ROWLOCK) WHERE Id={id}").SingleOrDefaultAsync();
    public async Task ConsumeAsync(Guid id, DateTime now) => await db.VerificationChallenges.Where(c => c.Id == id).ExecuteUpdateAsync(u => u.SetProperty(c => c.ConsumedAtUtc, now));
    public async Task PruneAsync(DateTime now)
    {
        await db.VerificationChallenges.Where(c => c.CreatedAtUtc < now.AddHours(-48)).ExecuteDeleteAsync();
        await db.CustomerSessions.Where(s => s.ExpiresAtUtc < now.AddDays(-30)).ExecuteDeleteAsync();
    }
    public Task<CustomerContact?> ContactAsync(string type, string destination) => db.CustomerContacts.SingleOrDefaultAsync(c => c.ContactType == type && c.NormalizedValue == destination);
    public Task<Customer> CustomerAsync(Guid id) => db.Customers.SingleAsync(c => c.Id == id);
    public void Add(Customer customer) => db.Customers.Add(customer);
    public async Task DemoteAsync(Guid customerId, string type) => await db.CustomerContacts.Where(c => c.CustomerId == customerId && c.ContactType == type && c.IsPrimary).ExecuteUpdateAsync(u => u.SetProperty(c => c.IsPrimary, false));
    public void Add(CustomerContact contact) => db.CustomerContacts.Add(contact);
    public Task<List<CustomerContact>> ContactsAsync(Guid id) => db.CustomerContacts.Where(c => c.CustomerId == id).ToListAsync();
    public Task<CustomerContact?> OwnedContactAsync(Guid id, Guid customerId) => db.CustomerContacts.SingleOrDefaultAsync(c => c.Id == id && c.CustomerId == customerId);
    public void Remove(CustomerContact contact) => db.CustomerContacts.Remove(contact);
    public Task<List<CustomerAddress>> ListAsync(Guid customerId) => db.CustomerAddresses.AsNoTracking().Where(a => a.CustomerId == customerId).OrderByDescending(a => a.IsDefault).ThenBy(a => a.CreatedAtUtc).ToListAsync();
    public Task<CustomerAddress?> FindAsync(Guid id) => db.CustomerAddresses.SingleOrDefaultAsync(a => a.Id == id);
    public Task<CustomerAddress?> OwnedAsync(Guid id, Guid customerId) => db.CustomerAddresses.SingleOrDefaultAsync(a => a.Id == id && a.CustomerId == customerId);
    public Task<int> CountAsync(Guid customerId) => db.CustomerAddresses.CountAsync(a => a.CustomerId == customerId);
    public async Task ClearDefaultsAsync(Guid customerId, Guid except) => await db.CustomerAddresses.Where(a => a.CustomerId == customerId && a.Id != except && a.IsDefault).ExecuteUpdateAsync(u => u.SetProperty(a => a.IsDefault, false));
    public void Add(CustomerAddress address) => db.CustomerAddresses.Add(address);
    public async Task<bool> DeleteAsync(Guid id, Guid customerId) => await db.CustomerAddresses.Where(a => a.Id == id && a.CustomerId == customerId).ExecuteDeleteAsync() != 0;
    public async Task RevokeTokenAsync(byte[] hash, DateTime now) => await db.CustomerSessions.Where(s => s.TokenHash == hash && s.RevokedAtUtc == null).ExecuteUpdateAsync(u => u.SetProperty(s => s.RevokedAtUtc, now));
    public Task<List<CustomerSession>> ActiveAsync(Guid customerId, DateTime now) => db.CustomerSessions.Where(s => s.CustomerId == customerId && s.RevokedAtUtc == null && s.ExpiresAtUtc > now).OrderBy(s => s.CreatedAtUtc).ToListAsync();
    public void Add(CustomerSession session) => db.CustomerSessions.Add(session);
    public async Task RevokeOthersAsync(Guid customerId, Guid? except, DateTime now) => await db.CustomerSessions.Where(s => s.CustomerId == customerId && (except == null || s.Id != except) && s.RevokedAtUtc == null).ExecuteUpdateAsync(u => u.SetProperty(s => s.RevokedAtUtc, now));
    public async Task RevokeAsync(Guid customerId, Guid sessionId, DateTime now) => await db.CustomerSessions.Where(s => s.CustomerId == customerId && s.Id == sessionId).ExecuteUpdateAsync(u => u.SetProperty(s => s.RevokedAtUtc, now));
    public Task<CustomerSession?> FindActiveAsync(byte[] hash, DateTime now) => db.CustomerSessions.AsNoTracking().FirstOrDefaultAsync(s => s.TokenHash == hash && s.RevokedAtUtc == null && s.ExpiresAtUtc > now && s.LastSeenAtUtc > now.AddDays(-7));
    public async Task TouchAsync(Guid sessionId, DateTime now) => await db.CustomerSessions.Where(s => s.Id == sessionId).ExecuteUpdateAsync(u => u.SetProperty(s => s.LastSeenAtUtc, now));
}
