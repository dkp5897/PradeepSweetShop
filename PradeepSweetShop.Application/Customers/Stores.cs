using PradeepSweetShop.Domain.Models;

namespace PradeepSweetShop.Application.Customers;

public interface IVerificationStore
{
    Task<(int Daily, int Hourly, bool CoolingDown)> RecentAsync(string type, string destination, DateTime now);
    Task SupersedeAsync(string type, string destination, DateTime now);
    void Add(VerificationChallenge challenge);
    Task<VerificationChallenge?> FindForUpdateAsync(Guid id);
    Task ConsumeAsync(Guid id, DateTime now);
    Task PruneAsync(DateTime now);
    Task<CustomerContact?> ContactAsync(string type, string destination);
    Task<Customer> CustomerAsync(Guid id);
    void Add(Customer customer);
    Task DemoteAsync(Guid customerId, string type);
    void Add(CustomerContact contact);
}
public interface ICustomerProfileStore
{
    Task<Customer> CustomerAsync(Guid id);
    Task<List<CustomerContact>> ContactsAsync(Guid id);
    Task<CustomerContact?> OwnedContactAsync(Guid id, Guid customerId);
    void Remove(CustomerContact contact);
}
public interface ICustomerAddressStore
{
    Task<List<CustomerAddress>> ListAsync(Guid customerId);
    Task<CustomerAddress?> FindAsync(Guid id);
    Task<CustomerAddress?> OwnedAsync(Guid id, Guid customerId);
    Task<int> CountAsync(Guid customerId);
    Task ClearDefaultsAsync(Guid customerId, Guid except);
    void Add(CustomerAddress address);
    Task<bool> DeleteAsync(Guid id, Guid customerId);
}
public interface ICustomerSessionStore
{
    Task RevokeTokenAsync(byte[] hash, DateTime now);
    Task<List<CustomerSession>> ActiveAsync(Guid customerId, DateTime now);
    void Add(CustomerSession session);
    Task RevokeOthersAsync(Guid customerId, Guid? except, DateTime now);
    Task RevokeAsync(Guid customerId, Guid sessionId, DateTime now);
    Task<CustomerSession?> FindActiveAsync(byte[] hash, DateTime now);
    Task TouchAsync(Guid sessionId, DateTime now);
}
