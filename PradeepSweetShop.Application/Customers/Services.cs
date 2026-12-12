using PradeepSweetShop.Application.Common;
using PradeepSweetShop.Application.DTOs;
using PradeepSweetShop.Application.Security;

namespace PradeepSweetShop.Application.Customers;

public interface ICustomerVerificationService
{
    Task<AppResult> RequestChallenge(CustomerActor actor, ChallengeRequest request, bool linking, CancellationToken cancellationToken = default);
    Task<AppResult> Verify(CustomerActor actor, VerifyChallengeRequest request, CancellationToken cancellationToken = default);
}
public interface ICustomerProfileService
{
    Task<AppResult> Me(CustomerActor actor);
    Task<AppResult> UpdateMe(CustomerActor actor, CustomerProfileRequest request);
    Task<AppResult> RemoveContact(CustomerActor actor, Guid id);
}
public interface ICustomerAddressService
{
    Task<AppResult> Addresses(CustomerActor actor);
    Task<AppResult> AddAddress(CustomerActor actor, CustomerAddressRequest request);
    Task<AppResult> UpdateAddress(CustomerActor actor, Guid id, CustomerAddressRequest request);
    Task<AppResult> DeleteAddress(CustomerActor actor, Guid id);
}
public interface ICustomerSessionService
{
    Task<AppResult> Logout(CustomerActor actor);
    Task<AppResult> LogoutAll(CustomerActor actor);
}
